using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Covers how far behind a subscription's reader is, and what marking a read may cost its pull.</summary>
[Collection("Post delivery transactions")]
public sealed class SubscriptionLagTests
{
    [Fact]
    public async Task GetSubscription_ShouldCountWhatWaits_UntilAPullReturnsIt()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        var start = host.Clock.GetUtcNow();
        await AppendAsync(host, id, start.AddMinutes(-3), start.AddMinutes(-2), start.AddMinutes(-1));

        Lag(await WaitingAsync(host, id, 3)).Should().Be((null, 3, false, start.AddMinutes(-3)));

        var first = (await host.Delivery.PullAsync(id, limit: 2)).ValueOrThrow();
        Lag(await ReadAsync(host, id)).Should().Be((start, 1, false, start.AddMinutes(-1)));

        await host.Delivery.PullAsync(id, first.Next);
        Lag(await ReadAsync(host, id)).Should().Be((start, 0, false, null));

        await AppendAsync(host, id, start);
        Lag(await WaitingAsync(host, id, 1)).Should().Be((start, 1, false, start));
        (await host.Delivery.GetAllSubscriptionsAsync(host.TenantId)).ValueOrThrow().Should().ContainSingle().Which.Pending.Should().Be(1);
    }

    [Fact]
    public async Task GetSubscription_ShouldStopCounting_WhenTheLogIsLong()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        // Autovacuum on a slow run would give the planner its statistics and hide index reads from the row count below.
        await ExecuteAsync(host, "ALTER TABLE scfd.subscription_event SET (autovacuum_enabled=false)");
        await AppendAsync(host, id, [.. Enumerable.Repeat(host.Clock.GetUtcNow(), DeliveryConstants.MaxPendingCount * 20)]);

        var behind = await WaitingAsync(host, id, DeliveryConstants.MaxPendingCount);
        behind.HasMorePending.Should().BeTrue();

        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var statistics = new NpgsqlCommand(
            "SELECT seq_tup_read+idx_tup_fetch FROM pg_stat_xact_user_tables WHERE relname='subscription_event'", connection);
        await using var transaction = await connection.BeginTransactionAsync();

        async Task<long> ReadRowsAsync()
        {
            return (long)(await statistics.ExecuteScalarAsync())!;
        }

        long before = await ReadRowsAsync();
        await PostgresSubscriptionLagRepository.GetAllAsync(connection, id, null, CancellationToken.None);
        (await ReadRowsAsync() - before).Should().BeInRange(1, DeliveryConstants.MaxPendingCount + 2,
            "the count stops there and the oldest event is one more, though this log has no planner statistics");

        await ExecuteAsync(host, """
            UPDATE scfd.subscriptions s SET (last_read_tx,last_read_id)=(SELECT e.tx,e.id FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id ORDER BY e.tx DESC,e.id DESC OFFSET @left LIMIT 1)
            """, ("left", DeliveryConstants.MaxPendingCount));
        var closer = await ReadAsync(host, id);
        (closer.Pending, closer.HasMorePending).Should().Be((DeliveryConstants.MaxPendingCount, false));
    }

    [Fact]
    public async Task Pull_ShouldAnswerWithoutWaiting_WhenASelectorChangeHoldsTheRow()
    {
        await using var host = await PostHost.StartAsync();
        var id = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "fairs", Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event] }, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow().Id;
        await AppendAsync(host, id, host.Clock.GetUtcNow());
        await WaitingAsync(host, id, 1);
        await using var change = new NpgsqlConnection(host.ConnectionString);
        await change.OpenAsync();
        await using (var transaction = await change.BeginTransactionAsync())
        {
            await PostgresSubscriptionRepository.UpdateSelectorAsync(change, transaction, id, """{"subjectTypes":["listing"]}""", 2, CancellationToken.None);

            var page = (await host.Delivery.PullAsync(id)).ValueOrThrow();
            page.Data.Should().ContainSingle();

            // A mark that waited would end in the command's own timeout, which throws here.
            await using var reader = new NpgsqlConnection(host.ConnectionString);
            await reader.OpenAsync();
            await PostgresSubscriptionLagRepository.MarkReadAsync(reader, id, ulong.MaxValue, long.MaxValue, host.Clock.GetUtcNow(), CancellationToken.None);
            (await ReadAsync(host, id)).LastReadAtUtc.Should().BeNull("the row was held, so nothing was written");
            await transaction.CommitAsync();

            await host.Delivery.PullAsync(id, page.Next);
        }

        var read = await ReadAsync(host, id);
        (read.LastReadAtUtc, read.Pending, read.SelectorVersion).Should().Be(((DateTimeOffset?)host.Clock.GetUtcNow(), (int?)0, (int?)2), "the next pull marks what the held one could not");
    }

    [Fact]
    public async Task Pull_ShouldAnswer_WhenTheReadCannotBeMarked()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        await AppendAsync(host, id, host.Clock.GetUtcNow());
        await WaitingAsync(host, id, 1);
        await ExecuteAsync(host, """
            CREATE FUNCTION scfd.refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'no writes'; END $$;
            CREATE TRIGGER refuse BEFORE UPDATE ON scfd.subscriptions FOR EACH ROW EXECUTE FUNCTION scfd.refuse()
            """);

        (await host.Delivery.PullAsync(id)).ValueOrThrow().Data.Should().ContainSingle();

        var read = await ReadAsync(host, id);
        (read.LastReadAtUtc, read.Pending).Should().Be((null, 1));
    }

    [Fact]
    public async Task Pull_ShouldKeepTheFurthestPosition_WhenASecondReaderStartsOver()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        var start = host.Clock.GetUtcNow();
        await AppendAsync(host, id, start, start, start);
        await WaitingAsync(host, id, 3);
        await host.Delivery.PullAsync(id);
        host.Clock.Advance(TimeSpan.FromMinutes(5));

        (await host.Delivery.PullAsync(id, limit: 1)).ValueOrThrow().HasMore.Should().BeTrue();

        Lag(await ReadAsync(host, id)).Should().Be((start.AddMinutes(5), 0, false, null));

        // The slower of two pulls sent at once: it read the row before the faster one marked it.
        await using var slower = new NpgsqlConnection(host.ConnectionString);
        await slower.OpenAsync();
        await PostgresSubscriptionLagRepository.MarkReadAsync(slower, id, 1, 1, start, CancellationToken.None);

        Lag(await ReadAsync(host, id)).Should().Be((start.AddMinutes(5), 0, false, null));
    }

    [Fact]
    public async Task Pull_ShouldMarkOncePerMinute_WhenItFindsNothingNew()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        var start = host.Clock.GetUtcNow();
        string? cursor = null;
        async Task<int> RoundTripsAsync()
        {
            using var trips = new RoundTripCounter();
            cursor = (await host.Delivery.PullAsync(id, cursor)).ValueOrThrow().Next;

            return trips.Count;
        }

        int marking = await RoundTripsAsync();
        host.Clock.Advance(TimeSpan.FromSeconds(59));
        int idle = await RoundTripsAsync();

        (await ReadAsync(host, id)).LastReadAtUtc.Should().Be(start);
        idle.Should().Be(marking - 1, "an idle poll reads the subscription and its events and writes nothing");

        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await RoundTripsAsync();
        (await ReadAsync(host, id)).LastReadAtUtc.Should().Be(start.AddMinutes(1));

        await AppendAsync(host, id, start);
        await WaitingAsync(host, id, 1);
        host.Clock.Advance(TimeSpan.FromSeconds(5));
        await RoundTripsAsync();
        Lag(await ReadAsync(host, id)).Should().Be((start.AddSeconds(65), 0, false, null), "a new event is marked at once");
    }

    [Fact]
    public async Task Pull_ShouldHideNoLaterEvent_WhenItsCursorPointsPastTheLog()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        await AppendAsync(host, id, host.Clock.GetUtcNow());
        await WaitingAsync(host, id, 1);
        string past = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{id:N}:{ulong.MaxValue}:{long.MaxValue}"));

        (await host.Delivery.PullAsync(id, past)).ValueOrThrow().Data.Should().BeEmpty();
        (await ReadAsync(host, id)).Pending.Should().Be(0);
        await AppendAsync(host, id, host.Clock.GetUtcNow());

        (await WaitingAsync(host, id, 1)).Pending.Should().Be(1);
    }

    [Fact]
    public async Task Pull_ShouldMarkOnlyTheTenantsRead_WhenACallerIsNamed()
    {
        await using var host = await PostHost.StartAsync();
        var id = await SubscribeAsync(host);
        await AppendAsync(host, id, host.Clock.GetUtcNow());
        await WaitingAsync(host, id, 1);
        await using var services = host.BuildServicesOfOneConnection();
        await using var scope = services.CreateAsyncScope();
        var feeds = scope.ServiceProvider.GetRequiredService<ModuleDeliveryBroker>();

        Task<Result<CursorPage<DeliveryEvent>>> PullAsync(Caller caller)
        {
            return feeds.PullAsync(id, null, 100, caller, CancellationToken.None);
        }

        (await PullAsync(new Caller(IsOperator: true, TenantId: null))).ValueOrThrow().Data.Should().ContainSingle();
        (await PullAsync(new Caller(IsOperator: false, Guid.NewGuid()))).Should().BeOfType<Result<CursorPage<DeliveryEvent>>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.NotFound);

        var unread = await ReadAsync(host, id);
        (unread.LastReadAtUtc, unread.Pending).Should().Be((null, 1));

        (await PullAsync(new Caller(IsOperator: false, host.TenantId))).ValueOrThrow().Data.Should().ContainSingle();

        var read = await ReadAsync(host, id);
        (read.LastReadAtUtc, read.Pending).Should().Be((host.Clock.GetUtcNow(), 0));
    }

    private static async Task<Guid> SubscribeAsync(PostHost host)
    {
        return (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow().Id;
    }

    private static async Task<SubscriptionModel> ReadAsync(PostHost host, Guid id)
    {
        return (await host.Delivery.GetSubscriptionAsync(id)).ValueOrThrow();
    }

    private static (DateTimeOffset? LastReadAt, int? Pending, bool HasMore, DateTimeOffset? OldestAt) Lag(SubscriptionModel read)
    {
        return (read.LastReadAtUtc, read.Pending, read.HasMorePending, read.OldestPendingAtUtc);
    }

    /// <summary>Reads until the count waits: a transaction anywhere on the server holds new events back.</summary>
    private static async Task<SubscriptionModel> WaitingAsync(
        PostHost host,
        Guid id,
        int pending)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        while (true)
        {
            var read = await ReadAsync(host, id);

            if (read.Pending == pending) return read;

            await Task.Delay(50, limit.Token);
        }
    }

    /// <summary>Appends one event per time to the log, in the order given.</summary>
    private static async Task AppendAsync(
        PostHost host,
        Guid id,
        params DateTimeOffset[] times)
    {
        await ExecuteAsync(host, """
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,payload)
            SELECT @id,gen_random_uuid(),gen_random_uuid()::text,'post.new',at,'{}' FROM unnest(@times) WITH ORDINALITY t(at,n) ORDER BY n
            """, ("id", id), ("times", times));
    }

    private static async Task ExecuteAsync(
        PostHost host,
        string sql,
        params (string Name, object Value)[] values)
    {
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }
}
