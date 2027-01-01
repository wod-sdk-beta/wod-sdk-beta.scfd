using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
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
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldFailAtTheSourcesStageAndRollBackEverything_WhenTheStoredUrlPublisherDescriptionAndRouteDiffer()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        var first = await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET url = 'https://moved.example/' WHERE key = @key", ("key", OlxConstants.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET description = 'Old description' WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_source_categories SET route = '/stale-route/' WHERE id = (SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1)");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        var eventsBefore = host.Parts.Events.SyncEvents.Count;
        _clock.Advance(TimeSpan.FromHours(1));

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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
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
    [InlineData("a null binding")]
    [InlineData("an enum bound twice with two set keys")]
    public async Task Sync_ShouldFailAtTheCompositionStageBeforeFilesAndBeforeAnySql_WhenTheDeclarationsBreakARule(string breakage)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, configure: services =>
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
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sync_ShouldFailAtTheCompositionStage_WhenASourceNamesAnotherPackagesPublisherThatIsAlreadyStored(bool isTheOwnerLoaded)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using (var earlier = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock))
            await earlier.SyncedAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: isTheOwnerLoaded, afisha: false, _clock, configure: services =>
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
    public async Task Sync_ShouldNameTheDuplicateKeyAtTheCompositionStage_WhenOneEnumIsBoundUnderTwoSetKeys()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, configure: services =>
            services.AddSingleton(Broken("an enum bound twice with two set keys")));

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Composition);
        error.Cause.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle().Which.Code.Should().Be("DuplicateKey");
        host.Parts.FileUploads.Uploads.Should().Be(0, "no logo is sent for a set the sync refuses");
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().BeEmpty();
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheSettingsStage_WhenAStoredSourceHasNoSettings()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);

        var first = await host.SyncedAsync();

        host.Parts.Reading.EligibleBeforeCommit.Should().BeEmpty("the hook runs before the commit");
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);

        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET url = 'https://moved.example/' WHERE key = @key", ("key", OlxConstants.SourceKey));
        (await host.SyncAsync()).ShouldFail();

        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds, "a failed sync leaves the previous set");
    }

    [Fact]
    public async Task Sync_ShouldRollBackThePublisherAndSourceWrites_WhenTheCategoryRangeFails()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using (var first = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(Rolled("Rolled", "rolled_categories"))))
            await first.SyncedAsync();
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        // A rename of both rows and a new package are written first; the other category set then fails the third range.
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, configure: services =>
            services.AddSingleton(Rolled("Renamed", "other_categories")).AddSingleton(PackageSamples.Package(
                [PackageSamples.Publisher("added", "Added")], [PackageSamples.Source("added_site", "added")])));

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        var statements = host.Parts.Sql.Statements.Select(statement => statement.Sql).ToArray();
        statements.Should().Contain(sql => sql.Contains("INSERT INTO scfd.content_publishers"))
            .And.Contain(sql => sql.Contains("INSERT INTO scfd.content_sources"), "both ranges ran before the failure");
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheCategoriesStageAndWriteNothing_WhenTwoMembersOfOneEnumShareAStoredName()
    {
        var key = new ContentSourceKey("conflict_site");
        ContentSourceCategoryBinding[] bindings = [ContentSourceCategoryBinding.Of<SameNameCategoryType>(key, "conflict_categories")];
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, configure: services =>
            services.AddSingleton(PackageSamples.Package(
                [PackageSamples.Publisher("conflict", "Conflict")], [PackageSamples.Source(key.Value, "conflict")], bindings)));

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        error.Type.Should().Be(AppErrorType.Validation);
        error.ContentSourceKey.Should().Be(key);
        error.Failures.Should().NotBeEmpty().And.AllSatisfy(failure => failure.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Code.Should().Be("DuplicateKey"));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().BeEmpty("the publisher and source inserts roll back too");
        host.Eligible.Ids.Should().BeEmpty();
    }

    /// <summary>Two members whose names differ only in letter case, so both would be stored as <c>tv</c>.</summary>
    public enum SameNameCategoryType
    {
        [EnumRoute("/first/")]
        Tv,

        [EnumRoute("/second/")]
        TV,
    }

    private static ContentPackageDeclaration Rolled(string name, string categorySetKey)
    {
        return PackageSamples.Package(
            [PackageSamples.Publisher("rolled", name)],
            [PackageSamples.Source("rolled_site", "rolled") with { Name = name }],
            [ContentSourceCategoryBinding.Of<ContentPackageSyncTests.RoutedCategoryType>(new("rolled_site"), categorySetKey)]);
    }

    private static ContentPackageDeclaration Broken(string breakage)
    {
        return breakage switch
        {
            "a second claim of the publisher" => OlxContentPackage.Declaration with { },
            "a declaration without a publisher" => PackageSamples.Package([], []),
            "a source of a foreign publisher" => PackageSamples.Package(
                [PackageSamples.Publisher("other_publisher", "Other")], [PackageSamples.Source("other_site", OlxConstants.OrganizationKey)]),
            "a binding of a foreign source" => PackageSamples.Package(
                [PackageSamples.Publisher("other_publisher", "Other")], [],
                [ContentSourceCategoryBinding.Of<OlxExternalCategoryType>(new ContentSourceKey(OlxConstants.SourceKey), "olx_uz_categories")]),
            "an enum bound twice with two set keys" => PackageSamples.Package(
                [PackageSamples.Publisher("other_publisher", "Other")], [PackageSamples.Source("other_site", "other_publisher")],
                [
                    ContentSourceCategoryBinding.Of<ContentPackageSyncTests.RoutedCategoryType>(new ContentSourceKey("other_site"), "first_categories"),
                    ContentSourceCategoryBinding.Of<ContentPackageSyncTests.RoutedCategoryType>(new ContentSourceKey("other_site"), "second_categories"),
                ]),
            "a null binding" =>
                PackageSamples.Package([PackageSamples.Publisher("other_publisher", "Other")], [], [null!]),
            _ => throw new ArgumentOutOfRangeException(nameof(breakage)),
        };
    }
}
