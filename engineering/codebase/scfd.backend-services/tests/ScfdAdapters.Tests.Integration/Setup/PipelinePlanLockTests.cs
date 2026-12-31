using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>The sync takes the scheduler's lock after the source rows, so no holder of it may wait for them.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class PipelinePlanLockTests
{
    // pg_locks spans the whole server, so each count keeps to this test's database.
    private const string AdvisoryWaiters = """
        SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted
            AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
        """;

    private const string RowWaiters = """
        SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND wait_event IN ('transactionid', 'tuple')
        """;

    /// <summary>Names each writer that takes the scheduler's lock and then writes a pipeline or a source's settings.</summary>
    public static TheoryData<string> Holders => ["start", "tick", "update", "stage", "auto-off", "catalog"];

    [Theory]
    [MemberData(nameof(Holders))]
    public async Task Sync_ShouldFinishBesideAHolderOfTheSchedulerLock_WhenItAlreadyWroteTheSourceRows(string holder)
    {
        await using var host = await SetupHost.StartAsync(SetupHost.NewClock(), services => services.AddScfdListingContentSources());
        var pipeline = (await host.ValueAsync<IRegistrationBroker, IReadOnlyList<PipelineModel>>(registry => registry.GetAllPipelinesAsync()))
            .Single(row => row.TargetKey == OlxPipelinePlan.ApartmentsRent);
        // Stale values make the sync write, and so lock, one row of each table it writes before the pipelines.
        await host.ExecuteAsync("""
            UPDATE scfd.content_publishers SET name = 'Old publisher';
            UPDATE scfd.content_sources SET name = 'Old source';
            UPDATE scfd.content_source_categories SET route = route || 'old/' WHERE external_key = 'real_estate_apartments_sale';
            UPDATE scfd.pipelines SET plan = jsonb_set(plan, '{limits,maxItems}', '59'), limits = jsonb_set(limits, '{maxItems}', '59');
            """);
        if (holder == "tick")
            await host.ExecuteAsync($"UPDATE scfd.schedules SET is_enabled = true WHERE pipeline_id = '{pipeline.Id}' AND type = 'capture'");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand("SELECT 1 FROM scfd.pipelines FOR UPDATE; SELECT 1 FROM scfd.content_source_settings FOR UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        // The holder takes the scheduler's lock, then stops at a row the rival holds.
        var holding = Task.Run(() => HoldAsync(host, holder, pipeline));
        await WaitForAsync(host, RowWaiters, holding);
        var syncing = Task.Run(() => host.Provider.SyncScfdContentPackagesAsync(CancellationToken.None));
        await WaitForAsync(host, AdvisoryWaiters, holding, syncing);
        (await host.ScalarAsync<long>("SELECT count(*) FROM (SELECT 1 FROM scfd.content_sources FOR UPDATE SKIP LOCKED) AS free"))
            .Should().Be(0, "the waiting sync already holds the source's row");
        await held.CommitAsync();

        await Task.WhenAll(holding, syncing).WaitAsync(TimeSpan.FromSeconds(30));

        var summary = (await syncing).Should().BeOfType<Result<ContentPackageSyncSummary>.Success>("no deadlock ended the sync").Subject.Value;
        (summary.ContentPublishersUpdated, summary.ContentSourcesUpdated, summary.CategoriesUpdated, summary.PipelineTargetsUpdated).Should().Be((1, 1, 1, 7));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.pipelines WHERE limits->>'maxItems' = '60'")).Should().Be(7);
    }

    /// <summary>Runs one real writer that takes the scheduler's lock; it fails the test when it fails.</summary>
    private static async Task HoldAsync(
        SetupHost host,
        string holder,
        PipelineModel pipeline)
    {
        switch (holder)
        {
            case "start":
                await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(pipeline.Id));
                break;
            case "tick":
                (await host.TickAsync()).Should().Be(1);
                break;
            case "update":
                await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.UpdatePipelineAsync(pipeline.Id,
                    new() { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = [] }));
                break;
            case "stage":
                await host.EnableStageAsync(pipeline.Id, WorkType.PostPreviewCapture, TimeSpan.FromMinutes(10));
                break;
            case "auto-off":
                await host.RunAsync<PipelineAutoOff, bool>(async autoOff =>
                {
                    await autoOff.AfterFailedRunAsync(pipeline.Id, CancellationToken.None);
                    return true;
                });
                break;
            default:
                await host.RunAsync<IContentSourceCatalogRecords, bool>(async records =>
                {
                    await records.RecordSetUpAsync("marketplace.olx_uz", [pipeline.ContentSourceId], overrideOff: true);
                    return true;
                });
                break;
        }
    }

    private static async Task WaitForAsync(
        SetupHost host,
        string waiters,
        params Task[] contenders)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await host.ScalarAsync<long>(waiters) == 0)
        {
            contenders.FirstOrDefault(contender => contender.IsFaulted)?.GetAwaiter().GetResult();
            contenders.Should().OnlyContain(contender => !contender.IsCompleted, "each contender waits");
            await Task.Delay(10, deadline.Token);
        }
    }
}
