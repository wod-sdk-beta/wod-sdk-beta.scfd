using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The sync holds one lock of its own and, with no pipeline plan, never waits for the scheduler's lock.</summary>
public sealed class ContentPackageSyncLockTests
{
    private const string StaleName = "Old OLX name";
    private const string ExtraSourceKey = "extra_site";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldWaitForTheSyncLockAndWriteOnlyAfterItsRelease_WhenAnotherConnectionHoldsIt()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await using var rival = await SyncLockHolder.AcquireAsync(connectionString);

        var pending = host.SyncAsync();
        await rival.WaitForWaitersAsync(1, pending);

        host.Parts.Sql.Statements.Should().NotContain(statement => statement.Sql.Contains("INSERT") || statement.Sql.Contains("UPDATE"),
            "the sync writes nothing before it holds the lock");
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().BeEmpty();
        host.Eligible.Ids.Should().BeEmpty("nothing is published before the commit");

        await rival.ReleaseAsync();
        var summary = (await pending).Should().BeOfType<Result<ContentPackageSyncSummary>.Success>().Subject.Value;

        summary.ContentPublishersAdded.Should().Be(2);
        summary.ContentSourcesAdded.Should().Be(2);
        host.Parts.Sql.Statements.Should().Contain(statement => statement.Sql.Contains("INSERT"));
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_sources")).Should().Be(2);
        host.Eligible.Ids.Should().BeEquivalentTo(summary.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldComplete_WhenAnotherConnectionHoldsTheSchedulerLock()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await using var scheduler = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await scheduler.OpenAsync();
        await using var held = await scheduler.BeginTransactionAsync();
        await using var take = new NpgsqlCommand(AdvisoryLocks.LockScheduler, scheduler, held);
        await take.ExecuteNonQueryAsync();
        // A sync that waited for the scheduler lock would be cancelled here.
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var result = await host.SyncAsync(deadline.Token);

        result.Should().BeOfType<Result<ContentPackageSyncSummary>.Success>();
    }

    [Fact]
    public async Task ModeChangeAndSync_ShouldKeepOneIdentityPerKeyAndTheOperatorsMode_WhenTheModeChangesWhileTheSyncWaits()
    {
        await using var world = await WorldAsync();
        await using var rival = await SyncLockHolder.AcquireAsync(world.ConnectionString);
        var syncing = world.Second.SyncAsync();
        await rival.WaitForWaitersAsync(1, syncing);

        var change = await ChangeModeAsync(world).WaitAsync(TimeSpan.FromSeconds(30));

        syncing.IsCompleted.Should().BeFalse("the mode change completed while the sync still waited");
        await rival.ReleaseAsync();
        await AssertOutcomeAsync(world, change, await syncing);
    }

    [Fact]
    public async Task ModeChangeAndSync_ShouldKeepOneIdentityPerKeyAndTheOperatorsMode_WhenTheyRunInParallel()
    {
        await using var world = await WorldAsync();

        var changing = ChangeModeAsync(world);
        var syncing = world.Second.SyncAsync();
        await Task.WhenAll(changing, syncing);

        await AssertOutcomeAsync(world, await changing, await syncing);
    }

    private static Task<Result> ChangeModeAsync(World world) =>
        world.First.RunAsync<IContentSourceModeService, Result>(
            service => service.UpdateModelProcessingModeAsync(world.OlxSourceId, ModelProcessingModeType.Manual));

    private static Task<ModelProcessingModeType?> ModeOfAsync(SyncHost host, Guid contentSourceId) =>
        host.RunAsync<IContentSourceSettingsRepository, ModelProcessingModeType?>(
            async repository => (await repository.GetByContentSourceIdAsync(contentSourceId))?.ModelProcessingModeType);

    private static async Task<string[]> IdentitiesAsync(string connectionString) => (await ContentStoreProbe.ScalarAsync<string>(connectionString, """
        SELECT string_agg(identity, ',' ORDER BY identity) FROM (
            SELECT 'publisher:' || key || '=' || id AS identity FROM scfd.content_publishers
            UNION ALL SELECT 'source:' || key || '=' || id FROM scfd.content_sources) rows
        """)).Split(',');

    private async Task<World> WorldAsync()
    {
        var database = await SyncHost.CreateDatabaseAsync();
        var connectionString = database.ConnectionString;
        var first = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await first.SyncedAsync();
        var olxSourceId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey));
        var identities = await IdentitiesAsync(connectionString);
        (await ModeOfAsync(first, olxSourceId)).Should().NotBe(ModelProcessingModeType.Manual, "the sync seeded the default");
        // The sync has a publisher to write back and a package to insert while the operator changes the mode.
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = @name WHERE key = @key",
            ("name", StaleName), ("key", OlxConstants.OrganizationKey));
        var second = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock, first.Parts.Files, services =>
            services.AddSingleton(PackageSamples.Package([PackageSamples.Publisher("extra_publisher", "Extra")], [PackageSamples.Source(ExtraSourceKey, "extra_publisher")])));

        return new World(database, first, second, olxSourceId, identities);
    }

    private static async Task AssertOutcomeAsync(
        World world,
        Result change,
        Result<ContentPackageSyncSummary> sync)
    {
        var connectionString = world.ConnectionString;

        change.Should().BeOfType<Result.Success>();
        var summary = sync.Should().BeOfType<Result<ContentPackageSyncSummary>.Success>().Subject.Value;
        summary.ContentPublishersUpdated.Should().Be(1, "the stale name is written back, whichever came first");
        (summary.ContentPublishersAdded, summary.ContentSourcesAdded).Should().Be((1, 1));
        (await ModeOfAsync(world.First, world.OlxSourceId)).Should().Be(ModelProcessingModeType.Manual, "the operator's mode survives the sync");
        var extraId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", ExtraSourceKey));
        (await ModeOfAsync(world.First, extraId)).Should().Be(ModelProcessingModeType.Off, "the sync seeds the default for the source it inserted");
        (await ContentStoreProbe.ScalarAsync<string>(connectionString, "SELECT name FROM scfd.content_publishers WHERE key = @key", ("key", OlxConstants.OrganizationKey)))
            .Should().NotBe(StaleName, "the sync's own write is not lost to the mode change");
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) - count(DISTINCT key) FROM scfd.content_publishers")).Should().Be(0);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) - count(DISTINCT key) FROM scfd.content_sources")).Should().Be(0);
        var after = await IdentitiesAsync(connectionString);
        after.Should().Contain(world.Identities, "no stored key took another id").And.HaveCount(world.Identities.Length + 2);
    }

    /// <summary>Holds two hosts over one database: the first has synced, the second loads one more package.</summary>
    private sealed class World(
        TestDatabase database,
        SyncHost first,
        SyncHost second,
        Guid olxSourceId,
        string[] identities) : IAsyncDisposable
    {
        internal string ConnectionString => database.ConnectionString;

        internal SyncHost First { get; } = first;

        internal SyncHost Second { get; } = second;

        internal Guid OlxSourceId { get; } = olxSourceId;

        internal string[] Identities { get; } = identities;

        public async ValueTask DisposeAsync()
        {
            await Second.DisposeAsync();
            await First.DisposeAsync();
            await database.DisposeAsync();
        }
    }
}
