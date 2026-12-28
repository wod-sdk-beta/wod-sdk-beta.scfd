using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Two hosts that load different packages over one database work only the sources they synced.</summary>
public sealed class ContentPackageSyncHostsTests
{
    private static readonly ScheduleDeclaration Hourly = new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };

    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Hosts_ShouldScheduleAndClaimOnlyTheirOwnSourcesWork_AndLeaveTheOthersRowsUntouched()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var alpha = await StartAsync(connectionString, "alpha");
        await using var beta = await StartAsync(connectionString, "beta");
        await alpha.SyncedAsync();
        await beta.SyncedAsync();
        var alphaSource = await SourceIdAsync(connectionString, "alpha");
        var betaSource = await SourceIdAsync(connectionString, "beta");
        alpha.Eligible.Ids.Should().Equal([alphaSource], "the host loaded one package");
        beta.Eligible.Ids.Should().Equal([betaSource]);
        var alphaPipeline = await DeclarePipelineAsync(alpha, alphaSource);
        var betaPipeline = await DeclarePipelineAsync(beta, betaSource);

        // Alpha ends with an item whose lease ran out, beta with one that still waits in the queue.
        await StartRunAsync(alpha, alphaPipeline);
        (await ClaimAllAsync(alpha)).Should().ContainSingle();
        await StartRunAsync(beta, betaPipeline);
        clock.Advance(TimeSpan.FromHours(2));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.schedules SET next_due_at = @due",
            ("due", clock.GetUtcNow().AddMinutes(-30)));
        var alphaWork = await RowsOfAsync(connectionString, alphaPipeline, alphaSource);
        var betaWork = await RowsOfAsync(connectionString, betaPipeline, betaSource);

        await QueueDueAsync(alpha);
        var alphaClaims = await ClaimAllAsync(alpha);

        alphaClaims.Select(claim => claim.Item.ContentSourceId).Should().Equal([alphaSource], "alpha takes its own expired lease and not beta's queued item");
        (await RowsOfAsync(connectionString, alphaPipeline, alphaSource)).Should().NotBe(alphaWork, "alpha worked its own rows");
        (await RowsOfAsync(connectionString, betaPipeline, betaSource)).Should().Be(betaWork, "beta's due time, queued item and status are as beta left them");
        var alphaWorked = await RowsOfAsync(connectionString, alphaPipeline, alphaSource);

        await QueueDueAsync(beta);
        var betaClaims = await ClaimAllAsync(beta);

        betaClaims.Select(claim => claim.Item.ContentSourceId).Should().Equal([betaSource], "beta takes its own queued item and not alpha's lease");
        (await RowsOfAsync(connectionString, betaPipeline, betaSource)).Should().NotBe(betaWork);
        (await RowsOfAsync(connectionString, alphaPipeline, alphaSource)).Should().Be(alphaWorked, "alpha's due time, lease and status are as alpha left them");
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value
        : throw new InvalidOperationException(((Result<T>.Failure)result).Error.Message);

    private static async Task<Guid> SourceIdAsync(string connectionString, string key) =>
        await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", key));

    private static async Task<Guid> DeclarePipelineAsync(SyncHost host, Guid contentSourceId) =>
        Value(await host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(
            registry => registry.DeclarePipelineAsync(new() { ContentSourceId = contentSourceId, Name = "Hosts", Schedules = [Hourly] }))).Id;

    private static async Task StartRunAsync(SyncHost host, Guid pipelineId) =>
        Value(await host.RunAsync<IRunBroker, Result<RunModel>>(runs => runs.StartAsync(pipelineId)));

    private static Task<int> QueueDueAsync(SyncHost host) =>
        host.RunAsync<RunScheduler, int>(scheduler => scheduler.QueueDueAsync());

    private static async Task<List<ScfdEngine.WorkClaim>> ClaimAllAsync(SyncHost host)
    {
        List<ScfdEngine.WorkClaim> claims = [];
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var claim = await host.RunAsync<WorkClaimer, ScfdEngine.WorkClaim?>(
                claimer => claimer.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None));
            if (claim is null)
                break;

            claims.Add(claim);
        }

        return claims;
    }

    /// <summary>Reads every column of a source's pipeline, schedules, runs, work items and settings as one text.</summary>
    private static async Task<string> RowsOfAsync(string connectionString, Guid pipelineId, Guid contentSourceId)
    {
        List<string> tables = [];
        foreach (var (table, column, id) in new[]
        {
            ("pipelines", "id", pipelineId), ("schedules", "pipeline_id", pipelineId), ("runs", "pipeline_id", pipelineId),
            ("work_item", "pipeline_id", pipelineId), ("content_source_settings", "content_source_id", contentSourceId),
        })
            tables.Add(await ContentStoreProbe.ScalarAsync<string>(connectionString,
                $"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY t::text)::text, '[]') FROM scfd.{table} t WHERE t.{column} = @id", ("id", id)));

        return string.Join('|', tables);
    }

    private Task<SyncHost> StartAsync(string connectionString, string name) =>
        SyncHost.StartAsync(connectionString, olx: false, afisha: false, clock, configure: services =>
        {
            services.AddScfdFetching();
            services.AddScfdReaders().BindGenericReaders(ContentSourceReadMethod.Page);
            services.AddScfdEngine();
            services.AddSingleton(PackageSamples.Package(
                [PackageSamples.Publisher($"{name}_publisher", name)], [PackageSamples.Source(name, $"{name}_publisher")]));
        });
}
