using System.Collections;
using System.Data;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Repositories;

using ItemResult = Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>;
using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Checks the range upsert every content repository shares against one repository over PostgreSQL.</summary>
/// <typeparam name="TRepository">The repository's contract.</typeparam>
/// <typeparam name="TEntity">The repository's row.</typeparam>
internal sealed class UpsertRangeConformance<TRepository, TEntity>
    where TRepository : class, IReadRepository<TEntity, Guid>, IUpsertRangeRepository<TEntity, Guid>
    where TEntity : class, IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    private static readonly UpsertRangeOptions PerItem =
        new() { ValidationProcessingMethod = RangeProcessingMethod.PerItem };

    /// <summary>Gets the repository's table.</summary>
    public required string Table { get; init; }

    /// <summary>Gets the step that stores the rows' parents and builds three valid rows no store holds.</summary>
    public required Func<RepositoryHost, Task<TEntity[]>> NewRowsAsync { get; init; }

    /// <summary>Gets the copy of a row under another candidate id.</summary>
    public required Func<TEntity, TEntity> WithNewId { get; init; }

    /// <summary>Gets the copy of a row with a valid change to a mutable field.</summary>
    public required Func<TEntity, TEntity> WithChange { get; init; }

    /// <summary>Gets the copy of a row its validator rejects.</summary>
    public required Func<TEntity, TEntity> WithInvalidField { get; init; }

    /// <summary>Gets the values that tell a row apart in bound parameters.</summary>
    public required Func<TEntity, object[]> OwnValues { get; init; }

    /// <summary>Upserts a range in a scope of its own.</summary>
    /// <param name="host">The host whose store takes the range.</param>
    /// <param name="range">The proposed rows.</param>
    /// <param name="options">The range's policies.</param>
    internal Task<RangeResult> UpsertAsync(
        RepositoryHost host,
        IReadOnlyList<TEntity> range,
        UpsertRangeOptions options = default)
    {
        return host.RunAsync<TRepository, RangeResult>(repository => repository.UpsertRangeAsync(range, options));
    }

    /// <summary>Upserts the valid rows of a range and keeps the invalid ones as failures.</summary>
    /// <param name="host">The host whose store takes the range.</param>
    /// <param name="range">The proposed rows.</param>
    internal Task<RangeResult> UpsertPerItemAsync(RepositoryHost host, IReadOnlyList<TEntity> range)
    {
        return UpsertAsync(host, range, PerItem);
    }

    internal async Task ReportEachActionAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var created = host.Clock.GetUtcNow();
        var rows = await NewRowsAsync(host);
        (await UpsertAsync(host, [rows[0], rows[1]])).Outcomes().Should().Equal(
            (UpsertActionType.Inserted, rows[0].Id),
            (UpsertActionType.Inserted, rows[1].Id));

        // PostgreSQL stores microseconds, so the extra ticks must not reach the row.
        host.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromTicks(7));
        var updated = created.AddHours(1);
        TEntity[] range = [WithChange(WithNewId(rows[1])), rows[2], WithNewId(rows[0])];
        var inputs = range.Select(row => row.ToString()).ToArray();

        (await UpsertAsync(host, range)).Outcomes().Should().Equal(
            (UpsertActionType.Updated, rows[1].Id),
            (UpsertActionType.Inserted, rows[2].Id),
            (UpsertActionType.Unchanged, rows[0].Id));
        range.Select(row => row.ToString()).Should().Equal(inputs, "the repository leaves its inputs alone");
        var times = await TimesAsync(host);
        times.Should().BeEquivalentTo(new Dictionary<Guid, (DateTimeOffset, DateTimeOffset)>
        {
            [rows[0].Id] = (created, created),
            [rows[1].Id] = (created, updated),
            [rows[2].Id] = (updated, updated),
        });

        host.Clock.Advance(TimeSpan.FromHours(1));
        (await UpsertAsync(host, [.. range.Select(WithNewId)])).Outcomes().Should().Equal(
            (UpsertActionType.Unchanged, rows[1].Id),
            (UpsertActionType.Unchanged, rows[2].Id),
            (UpsertActionType.Unchanged, rows[0].Id));
        (await TimesAsync(host)).Should().BeEquivalentTo(times);
    }

    internal async Task StopAtomicValidationBeforeSqlAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<TRepository>();
        var opened = CountOpens(scope.ServiceProvider);

        var result = await repository.UpsertRangeAsync([rows[0], WithInvalidField(rows[1]), rows[2], null!]);

        result.Causes().Positions().Should().Equal(
            (RangeWriteFailureType.Validation, 1),
            (RangeWriteFailureType.Validation, 3));
        opened().Should().Be(0);
        (await repository.CountAsync()).Should().Be(0);
    }

    internal async Task KeepOriginalPositionsAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        (await UpsertAsync(host, [rows[2]])).Outcomes().Should().ContainSingle();

        var result = await UpsertPerItemAsync(
            host, [null!, rows[0], WithInvalidField(rows[1]), WithChange(WithNewId(rows[2]))]);

        var items = result.Items();
        items.Select(item => item.IsSuccess).Should().Equal(false, true, false, true);
        items.OfType<ItemResult.Failure>().Select(item => item.Error).Positions().Should().Equal(
            (RangeWriteFailureType.Validation, 0),
            (RangeWriteFailureType.Validation, 2));
        items.OfType<ItemResult.Success>().Select(item => (item.Value.ActionType, item.Value.StoredValue))
            .Should().Equal((UpsertActionType.Inserted, rows[0].Id), (UpsertActionType.Updated, rows[2].Id));
        (await TimesAsync(host)).Keys.Should().BeEquivalentTo([rows[0].Id, rows[2].Id]);
    }

    internal async Task RejectEveryRepeatAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        TEntity[] range = [rows[0], rows[1], WithChange(WithNewId(rows[0]))];

        (await UpsertAsync(host, range)).Causes().Positions().Should().Equal(
            (RangeWriteFailureType.Validation, 0),
            (RangeWriteFailureType.Validation, 2));
        (await TimesAsync(host)).Should().BeEmpty();

        (await UpsertPerItemAsync(host, range)).Items().Select(item => item.IsSuccess)
            .Should().Equal(false, true, false);
        (await TimesAsync(host)).Keys.Should().Equal(rows[1].Id);
    }

    internal async Task SkipSqlWithoutEligibleRowsAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<TRepository>();
        var opened = CountOpens(scope.ServiceProvider);
        TEntity[] invalid = [WithInvalidField(rows[0]), null!];

        (await repository.UpsertRangeAsync([])).Items().Should().BeEmpty();
        (await repository.UpsertRangeAsync([], PerItem)).Items().Should().BeEmpty();
        (await repository.UpsertRangeAsync(invalid)).Causes().Should().HaveCount(2);
        (await repository.UpsertRangeAsync(invalid, PerItem)).Items().Should().HaveCount(2)
            .And.OnlyContain(item => !item.IsSuccess);

        opened().Should().Be(0);
    }

    internal async Task RefuseUnsupportedOptionsBeforeTheListAsync()
    {
        const RangeProcessingMethod undefined = (RangeProcessingMethod)99;
        await using var host = await RepositoryHost.StartAsync();

        foreach (var range in new IReadOnlyList<TEntity>[] { new UnreadableList(), [] })
        {
            var perItem = () => UpsertAsync(
                host, range, new() { WriteProcessingMethod = RangeProcessingMethod.PerItem });
            var validation = () => UpsertAsync(host, range, new() { ValidationProcessingMethod = undefined });
            var write = () => UpsertAsync(host, range, new() { WriteProcessingMethod = undefined });

            await perItem.Should().ThrowAsync<NotSupportedException>();
            await validation.Should().ThrowAsync<ArgumentOutOfRangeException>();
            await write.Should().ThrowAsync<ArgumentOutOfRangeException>();
        }
    }

    internal async Task LeaveTheCallersTransactionOpenAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<TRepository>();
        var database = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Database;

        await using (var transaction = await database.BeginTransactionAsync())
        {
            (await repository.UpsertRangeAsync(rows)).Outcomes().Should()
                .OnlyContain(item => item.Action == UpsertActionType.Inserted);
            database.CurrentTransaction.Should().BeSameAs(transaction);
            (await repository.CountAsync()).Should().Be(3);
            (await TimesAsync(host)).Should().BeEmpty("the caller has not committed");
            await transaction.RollbackAsync();
        }

        (await TimesAsync(host)).Should().BeEmpty();
        await using (var transaction = await database.BeginTransactionAsync())
        {
            (await repository.UpsertRangeAsync([rows[0]])).Outcomes().Should().ContainSingle();
            await transaction.CommitAsync();
        }

        (await TimesAsync(host)).Keys.Should().Equal(rows[0].Id);
        (await repository.UpsertRangeAsync([rows[1]])).Outcomes().Should().ContainSingle();
        (await TimesAsync(host)).Keys.Should().BeEquivalentTo([rows[0].Id, rows[1].Id], "its own transaction commits");
        database.CurrentTransaction.Should().BeNull();
    }

    internal async Task RefuseTrackedRowsAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        (await UpsertAsync(host, [rows[0]])).Outcomes().Should().ContainSingle();
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<TRepository>();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var tracked = await context.Set<TEntity>().SingleAsync(row => row.Id == rows[0].Id);

        var overlapping = () => repository.UpsertRangeAsync([WithChange(WithNewId(rows[0]))]);
        await overlapping.Should().ThrowAsync<InvalidOperationException>();
        (await repository.UpsertRangeAsync([rows[1]])).Outcomes().Should().ContainSingle("no tracked row has its key");

        tracked.UpdatedAt = tracked.UpdatedAt.AddHours(1);
        var pending = () => repository.UpsertRangeAsync([rows[2]]);
        await pending.Should().ThrowAsync<InvalidOperationException>();
        context.Entry(tracked).State.Should().Be(EntityState.Modified, "the caller's tracked work stays");
        (await TimesAsync(host)).Keys.Should().BeEquivalentTo([rows[0].Id, rows[1].Id]);
    }

    internal async Task KeepRejectedRowsOutOfSqlAsync()
    {
        using var sql = new SqlRecorder();
        await using var host = await RepositoryHost.StartAsync(sql.Register);
        var rows = await NewRowsAsync(host);
        sql.Reset();

        var result = await UpsertPerItemAsync(host, [rows[0], WithInvalidField(rows[1]), rows[2]]);

        result.Items().Select(item => item.IsSuccess).Should().Equal(true, false, true);
        var statements = sql.Statements;
        statements.Should().HaveCount(3, "a range takes one conflict check, one write and one readback");
        statements[1].Values.Should().Contain(OwnValues(rows[0])).And.Contain(OwnValues(rows[2]));
        statements.SelectMany(statement => statement.Values).Should().NotContain(OwnValues(rows[1]));
    }

    internal async Task ReturnTheWinnersIdsAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        TEntity[] range = [WithNewId(rows[0]), WithChange(WithNewId(rows[1])), rows[2]];

        var result = await UpsertRangeRival.RaceAsync(
            host,
            async rival => (await rival.GetRequiredService<TRepository>().UpsertRangeAsync([rows[0], rows[1]]))
                .Outcomes().Should().HaveCount(2),
            () => UpsertAsync(host, range));

        result.Outcomes().Should().Equal(
            (UpsertActionType.Unchanged, rows[0].Id),
            (UpsertActionType.Updated, rows[1].Id),
            (UpsertActionType.Inserted, rows[2].Id));
    }

    internal async Task ReportTheRivalsUpdateAsUnchangedAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        (await UpsertAsync(host, [rows[0]])).Outcomes().Should().ContainSingle();
        var changed = WithChange(rows[0]);

        // The write waits on the rival's row, finds it holds what it proposes and reads the stored row back.
        var result = await UpsertRangeRival.RaceAsync(
            host,
            async rival => (await rival.GetRequiredService<TRepository>().UpsertRangeAsync([changed]))
                .Outcomes().Should().Equal((UpsertActionType.Updated, rows[0].Id)),
            () => UpsertAsync(host, [WithNewId(changed), rows[1]]));

        result.Outcomes().Should().Equal((UpsertActionType.Unchanged, rows[0].Id), (UpsertActionType.Inserted, rows[1].Id));
    }

    internal async Task UndoTheRangeWhenTheReadbackMissesARowAsync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var rows = await NewRowsAsync(host);
        await using (var scope = host.Services.CreateAsyncScope())
            await UpsertRangeRival.ExecuteAsync(scope.ServiceProvider, $"""
                CREATE FUNCTION scfd.skip_row() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RETURN NULL; END $$;
                CREATE TRIGGER skip_row BEFORE INSERT ON scfd.{Table}
                    FOR EACH ROW WHEN (NEW.id = '{rows[0].Id}') EXECUTE FUNCTION scfd.skip_row();
                """);

        var result = await UpsertPerItemAsync(host, [rows[0], null!, rows[1], rows[2]]);

        result.Causes().Positions().Should().Equal(
            (RangeWriteFailureType.Write, 0),
            (RangeWriteFailureType.Validation, 1));
        (await TimesAsync(host)).Should().BeEmpty();
    }

    internal async Task LogOneSummaryPerCompletedRangeAsync()
    {
        using var log = new RangeEventRecorder();
        await using var host = await RepositoryHost.StartAsync(services =>
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(log)));
        var rows = await NewRowsAsync(host);
        var seeded = log.Events.Count;

        (await UpsertAsync(host, [rows[0], rows[1]])).Outcomes().Should().HaveCount(2);
        (await UpsertAsync(host, [WithInvalidField(rows[2])])).Causes().Should().ContainSingle();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Database;
            await using var transaction = await database.BeginTransactionAsync();
            TEntity[] range = [WithChange(rows[0]), rows[1], WithInvalidField(rows[2]), null!];
            (await scope.ServiceProvider.GetRequiredService<TRepository>().UpsertRangeAsync(range, PerItem))
                .Items().Should().HaveCount(4);
        }

        var events = log.Events.Skip(seeded).ToArray();
        events.Should().HaveCount(2, "a failed range logs nothing")
            .And.OnlyContain(item => item.Level == LogLevel.Debug && item.Properties.ContainsKey("ElapsedMs"));
        events[0].Properties.Should().Contain(
            Summary(inserted: 2, updated: 0, unchanged: 0, rejected: 0, isProvisional: false));
        events[1].Properties.Should().Contain(
            Summary(inserted: 0, updated: 1, unchanged: 1, rejected: 2, isProvisional: true));
    }

    private static Dictionary<string, object?> Summary(
        int inserted,
        int updated,
        int unchanged,
        int rejected,
        bool isProvisional)
    {
        return new()
        {
            ["EntityType"] = typeof(TEntity).Name,
            ["InsertedCount"] = inserted,
            ["UpdatedCount"] = updated,
            ["UnchangedCount"] = unchanged,
            ["RejectedCount"] = rejected,
            ["FailedCount"] = 0,
            ["IsProvisional"] = isProvisional,
        };
    }

    private static async Task<Dictionary<Guid, (DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)>> TimesAsync(
        RepositoryHost host)
    {
        return (await host.RunAsync<TRepository, IReadOnlyList<TEntity>>(repository => repository.GetAllAsync()))
            .ToDictionary(row => row.Id, row => (row.CreatedAt, row.UpdatedAt));
    }

    private static Func<int> CountOpens(IServiceProvider services)
    {
        var count = 0;
        services.GetRequiredService<ScfdDbContext>().Database.GetDbConnection().StateChange +=
            (_, change) => count += change.CurrentState == ConnectionState.Open ? 1 : 0;
        return () => count;
    }

    /// <summary>Throws on any read, so a passing guard proves it ran first.</summary>
    private sealed class UnreadableList : IReadOnlyList<TEntity>
    {
        public int Count => throw new InvalidDataException("The range was counted.");

        public TEntity this[int index] => throw new InvalidDataException("The range was read.");

        public IEnumerator<TEntity> GetEnumerator()
        {
            throw new InvalidDataException("The range was walked.");
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
