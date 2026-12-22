using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>A failed sync reports one typed failure, rolls everything back and publishes nothing.</summary>
public sealed class ContentPackageSyncFailureTests
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldFailAtTheSourcesStageAndRollBackEverything_WhenTheStoredUrlPublisherDescriptionAndRouteDiffer()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        var first = await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET url = 'https://moved.example/' WHERE key = @key", ("key", OlxConstants.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET description = 'Old description' WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_source_categories SET route = '/stale-route/' WHERE id = (SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1)");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        var eventsBefore = host.Parts.Events.SyncEvents.Count;
        clock.Advance(TimeSpan.FromHours(1));

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().Be(new ContentSourceKey(OlxConstants.SourceKey));
        error.ContentPublisherKey.Should().Be(new WoD.Sdk.Beta.Be.Omd.Organizations.Models.OrganizationKey(OlxConstants.OrganizationKey));
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.Type.Should().Be(RangeWriteFailureType.Write);
        error.Metadata.Should().BeNull();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before, "the publisher and route updates roll back with the failed source range");
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds, "a failed sync leaves the previous set");
        host.Parts.Events.SyncEvents.Skip(eventsBefore).Should().ContainSingle().Which.Level.Should().Be(LogLevel.Error);
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheSourcesStageAndRollBackEverything_WhenTheStoredSourceBelongsToAnotherPublisher()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        await host.SyncedAsync();
        var other = RepositoryRows.Publisher("other_publisher");
        await host.StorePublisherAsync(other);
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.content_sources SET content_publisher_id = @id, content_publisher_key = @key WHERE key = @source",
            ("id", other.Id), ("key", other.Key.Value), ("source", OlxConstants.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET description = 'Old description' WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().Be(new ContentSourceKey(OlxConstants.SourceKey));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Theory]
    [InlineData("a second claim of the publisher")]
    [InlineData("a declaration without a publisher")]
    [InlineData("a source of a foreign publisher")]
    [InlineData("a binding of a foreign source")]
    public async Task Sync_ShouldFailAtTheCompositionStageBeforeFilesAndBeforeAnySql_WhenTheDeclarationsBreakARule(string breakage)
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock, configure: services =>
            services.AddSingleton(Broken(breakage)));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Eligible.Publish([Guid.CreateVersion7()]);
        var previous = host.Eligible.Ids.ToArray();

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Composition);
        error.Type.Should().Be(AppErrorType.Validation);
        error.Cause.Should().BeOfType<WoD.Sdk.Beta.Be.Foundation.Validation.ValidationError>();
        host.Parts.FileStore.Lookups.Should().Be(0);
        host.Parts.FileUploads.Uploads.Should().Be(0);
        host.Parts.Sql.Statements.Should().BeEmpty();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(previous);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Sync_ShouldFailAtTheCompositionStage_WhenASourceNamesAnotherPackagesPublisherThatIsAlreadyStored(
        bool isTheOwnerLoaded,
        bool isTheStoredPublisherRegistered)
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using (var earlier = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock))
            await earlier.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET is_registered = @registered WHERE key = @key",
            ("registered", isTheStoredPublisherRegistered), ("key", OlxConstants.OrganizationKey));
        await using var host = await SyncHost.StartAsync(connectionString, olx: isTheOwnerLoaded, afisha: false, clock, configure: services =>
            services.AddSingleton(PackageSamples.Package(
                [PackageSamples.Publisher("other_publisher", "Other")], [PackageSamples.Source("other_site", OlxConstants.OrganizationKey)])));
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_publishers WHERE key = @key", ("key", OlxConstants.OrganizationKey)))
            .Should().Be(1, "the publisher the foreign source names is stored");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Eligible.Publish([Guid.CreateVersion7()]);
        var previous = host.Eligible.Ids.ToArray();

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Composition);
        error.Type.Should().Be(AppErrorType.Validation);
        error.Cause.Should().BeOfType<WoD.Sdk.Beta.Be.Foundation.Validation.ValidationError>().Which.Failures.Should().ContainSingle()
            .Which.Code.Should().Be("ForeignPublisher");
        host.Parts.FileStore.Lookups.Should().Be(0);
        host.Parts.FileUploads.Uploads.Should().Be(0);
        host.Parts.Sql.Statements.Should().BeEmpty();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(previous);
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheSettingsStage_WhenAStoredSourceHasNoSettings()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        var first = await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "DELETE FROM scfd.content_source_settings WHERE content_source_id = (SELECT id FROM scfd.content_sources WHERE key = @key)", ("key", OlxConstants.SourceKey));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Settings);
        error.Type.Should().Be(AppErrorType.DataIntegrity);
        error.Cause.Should().NotBeNull();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before, "no settings row is written for a source that was not inserted");
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldRollBackAllThreeRangesAndSettings_WhenAHookVetoesTheAppliedWrites()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Parts.Reading.Veto = AppErrorFactory.Conflict("Rejected after settings were written.");

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Settings);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Cause!.Message.Should().Be("Rejected after settings were written.");
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheCommitStageAndRollBackAllThreeRanges_WhenTwoRoutesCollideAtCommit()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        var first = await host.SyncedAsync();
        // A stale row under another member name keeps the route the declared member re-inserts.
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.content_source_categories SET external_key = 'retired_member' WHERE id = (SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1)");
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = 'Old OLX name' WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET name = 'Old OLX source' WHERE key = @key", ("key", OlxConstants.SourceKey));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Commit);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Cause.Should().NotBeNull();
        error.Failures.Should().BeEmpty("a deferred failure names no input");
        error.ContentSourceKey.Should().BeNull();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before, "the publisher, source and category ranges roll back together");
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldPropagateCancellation_AndWriteAndPublishNothing()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var sync = () => host.SyncAsync(cancellation.Token);

        await sync.Should().ThrowAsync<OperationCanceledException>();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEmpty();
        host.Parts.Events.SyncEvents.Should().BeEmpty("a cancelled sync records no terminal event");
    }

    [Fact]
    public async Task Sync_ShouldLogTheUnknownOutcomeOnceAndPropagate_WhenTheCommitAcknowledgementIsLost()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        host.Parts.LostCommit.IsArmed = true;

        var sync = () => host.SyncAsync();

        await sync.Should().ThrowAsync<NpgsqlException>();
        host.Parts.LostCommit.IsArmed = false;
        var unknown = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        unknown.Id.Should().Be(2104);
        unknown.Level.Should().Be(LogLevel.Error);
        unknown.Properties["ExceptionType"].Should().Be(nameof(NpgsqlException));
        host.Eligible.Ids.Should().BeEmpty("a sync whose commit is unproven publishes nothing");
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_publishers")).Should().Be(1, "the server had committed");
    }

    [Fact]
    public async Task Sync_ShouldPublishTheEligibleIdsOnlyAfterTheCommit_AndKeepThePreviousSetWhenALaterSyncFails()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);

        var first = await host.SyncedAsync();

        host.Parts.Reading.EligibleBeforeCommit.Should().BeEmpty("the hook runs before the commit");
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);

        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET url = 'https://moved.example/' WHERE key = @key", ("key", OlxConstants.SourceKey));
        (await host.SyncAsync()).ShouldFail();

        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds, "a failed sync leaves the previous set");
    }

    private static ContentPackageDeclaration Broken(string breakage) => breakage switch
    {
        "a second claim of the publisher" => OlxContentPackage.Declaration with { },
        "a declaration without a publisher" => PackageSamples.Package([], []),
        "a source of a foreign publisher" => PackageSamples.Package(
            [PackageSamples.Publisher("other_publisher", "Other")], [PackageSamples.Source("other_site", OlxConstants.OrganizationKey)]),
        "a binding of a foreign source" => PackageSamples.Package(
            [PackageSamples.Publisher("other_publisher", "Other")], [],
            [ContentSourceCategoryBinding.Of<OlxExternalCategoryType>(new ContentSourceKey(OlxConstants.SourceKey))]),
        _ => throw new ArgumentOutOfRangeException(nameof(breakage)),
    };
}
