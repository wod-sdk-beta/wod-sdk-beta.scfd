using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Data.Sessions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The OLX and Afisha startup sync on Postgres: first run, replay, changes, restoration and settings.</summary>
public sealed class ContentPackageSyncTests
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    private const int RoutedOlxMembers = 917;

    [Fact]
    public async Task Sync_ShouldInsertOlxAndAfishaWithSettingsAndOneCategoryPerOlxMember_OnTheFirstRun()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);

        var summary = await host.SyncedAsync();

        summary.ContentPublishersAdded.Should().Be(2);
        summary.ContentSourcesAdded.Should().Be(2);
        summary.CategoriesAdded.Should().Be(RoutedOlxMembers);
        (summary.ContentPublishersUpdated + summary.ContentPublishersRestored + summary.ContentSourcesUpdated + summary.ContentSourcesRestored
            + summary.CategoriesUpdated).Should().Be(0);
        var sources = await host.RunAsync<IContentSourceRepository, IReadOnlyList<ContentSourceEntity>>(repository => repository.GetAllAsync());
        sources.Select(source => source.Key.Value).Should().BeEquivalentTo(["olx_uz_website", "afisha_website"]);
        summary.AddedContentSourceIds.Should().BeEquivalentTo(sources.Select(source => source.Id));
        summary.AcceptedContentSourceIds.Should().BeEquivalentTo(sources.Select(source => source.Id));
        host.Eligible.Ids.Should().BeEquivalentTo(summary.AcceptedContentSourceIds);
        foreach (var source in sources)
        {
            var settings = await host.RunAsync<IContentSourceSettingsRepository, object?>(async repository => await repository.GetByContentSourceIdAsync(source.Id));
            settings.Should().NotBeNull($"{source.Key.Value} gets its settings row with the sync");
        }

        var olx = sources.Single(source => source.Key.Value == "olx_uz_website");
        var categories = await host.RunAsync<IContentSourceCategoryRepository, int>(async repository => (await repository.GetBySourceIdAsync(olx.Id)).Count);
        categories.Should().Be(RoutedOlxMembers);
    }

    [Fact]
    public async Task Sync_ShouldSyncThePackageOnce_WhenTheSameInstanceIsRegisteredTwice()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        var package = PackageSamples.Package(
            [PackageSamples.Publisher("twice_publisher", "Twice")], [PackageSamples.Source("twice_site", "twice_publisher")]);
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, clock,
            configure: services => services.AddSingleton(package).AddSingleton(package));

        var summary = await host.SyncedAsync();

        summary.ContentPublishersAdded.Should().Be(1);
        summary.ContentSourcesAdded.Should().Be(1);
    }

    [Fact]
    public async Task Sync_ShouldAddEachCategoryOnce_WhenOnePackageListsTheSameBindingTwice()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        var binding = ContentSourceCategoryBinding.Of<OlxExternalCategoryType>(new ContentSourceKey(OlxConstants.SourceKey));
        var repeated = OlxContentPackage.Declaration with { CategoryBindings = [binding, binding] };
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, clock,
            configure: services => services.AddSingleton(repeated));

        var summary = await host.SyncedAsync();

        summary.CategoriesAdded.Should().Be(RoutedOlxMembers);
    }

    [Fact]
    public async Task Sync_ShouldWriteNothingAndKeepEveryRowColumnForColumn_WhenNothingChangedSinceTheLastRun()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        var first = await host.SyncedAsync();
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        clock.Advance(TimeSpan.FromHours(1));

        var replay = await host.SyncedAsync();

        replay.Should().BeEquivalentTo(new ContentPackageSyncSummary { AcceptedContentSourceIds = first.AcceptedContentSourceIds });
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldUpdateOnlyThePublisher_WhenItsStoredNameDiffersFromTheDeclaredOne()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = 'Old OLX name' WHERE key = @key",
            ("key", OlxConstants.OrganizationKey));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        clock.Advance(TimeSpan.FromHours(1));

        var summary = await host.SyncedAsync();

        summary.ContentPublishersUpdated.Should().Be(1);
        (summary.ContentPublishersAdded + summary.ContentPublishersRestored + summary.ContentSourcesAdded + summary.ContentSourcesUpdated
            + summary.ContentSourcesRestored + summary.CategoriesAdded + summary.CategoriesUpdated).Should().Be(0);
        var after = await ContentStoreProbe.AllRowsAsync(connectionString);
        after.Except(before).Should().ContainSingle().Which.Should().StartWith("content_publishers|");
        before.Except(after).Should().ContainSingle().Which.Should().StartWith("content_publishers|");
    }

    [Fact]
    public async Task Sync_ShouldUpdateOnlyTheCategoryRoute_WhenItsStoredRouteDiffersFromTheDeclaredOne()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        var id = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1");
        var route = await ContentStoreProbe.ScalarAsync<string>(connectionString, "SELECT route FROM scfd.content_source_categories WHERE id = @id", ("id", id));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_source_categories SET route = '/stale-route/' WHERE id = @id", ("id", id));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        clock.Advance(TimeSpan.FromHours(1));

        var summary = await host.SyncedAsync();

        summary.CategoriesUpdated.Should().Be(1);
        (summary.ContentPublishersUpdated + summary.ContentSourcesUpdated + summary.CategoriesAdded).Should().Be(0);
        (await ContentStoreProbe.ScalarAsync<string>(connectionString, "SELECT route FROM scfd.content_source_categories WHERE id = @id", ("id", id)))
            .Should().Be(route);
        var after = await ContentStoreProbe.AllRowsAsync(connectionString);
        after.Except(before).Should().ContainSingle().Which.Should().StartWith("content_source_categories|").And.Contain(id.ToString());
    }

    [Fact]
    public async Task Sync_ShouldKeepThePublisherInsertedByKeyAndUseItAsTheParentOfTheNewSource()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        var existing = RepositoryRows.Publisher(OlxConstants.OrganizationKey);
        await host.StorePublisherAsync(existing);

        var summary = await host.SyncedAsync();

        summary.ContentPublishersAdded.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        await using var verify = host.Services.CreateAsyncScope();
        var stored = verify.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var sources = verify.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        (await stored.GetByKeyAsync(existing.Key))!.Id.Should().Be(existing.Id);
        (await sources.GetByKeyAsync(new(OlxConstants.SourceKey)))!.ContentPublisherId.Should().Be(existing.Id);
        var afisha = await stored.GetByKeyAsync(new(AfishaContentPackage.OrganizationKey));
        afisha.Should().NotBeNull();
        (await sources.GetByKeyAsync(new(AfishaContentPackage.SourceKey)))!.ContentPublisherId.Should().Be(afisha!.Id);
    }

    [Fact]
    public async Task Sync_ShouldUseAnUnchangedSourceAsTheParentOfANewCategory()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        var sourceId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "DELETE FROM scfd.content_source_categories WHERE id = (SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1)");
        var sourcesBefore = (await ContentStoreProbe.AllRowsAsync(connectionString)).Where(row => row.StartsWith("content_sources|")).ToArray();
        clock.Advance(TimeSpan.FromHours(1));

        var summary = await host.SyncedAsync();

        summary.CategoriesAdded.Should().Be(1);
        (summary.ContentSourcesAdded + summary.ContentSourcesUpdated + summary.ContentSourcesRestored).Should().Be(0);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Where(row => row.StartsWith("content_sources|")).Should().Equal(sourcesBefore);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_source_categories WHERE content_source_id = @id", ("id", sourceId)))
            .Should().Be(RoutedOlxMembers);
    }

    [Fact]
    public async Task Sync_ShouldRestoreALegacyUnregisteredPublisherAndSourceOnce_WithNoOrdinaryUpdate_AndNotAgainOnReplay()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        var publisherId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_publishers WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        var sourceId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET is_registered = false WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET is_registered = false WHERE key = @key", ("key", OlxConstants.SourceKey));
        // A legacy row also differs in its name; the restoration still counts once and no ordinary update.
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET name = 'Legacy name' WHERE key = @key", ("key", OlxConstants.SourceKey));
        clock.Advance(TimeSpan.FromHours(1));

        var restored = await host.SyncedAsync();

        restored.ContentPublishersRestored.Should().Be(1);
        restored.ContentSourcesRestored.Should().Be(1);
        (restored.ContentPublishersUpdated + restored.ContentSourcesUpdated + restored.ContentPublishersAdded + restored.ContentSourcesAdded
            + restored.CategoriesAdded + restored.CategoriesUpdated).Should().Be(0);
        (await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_publishers WHERE key = @key", ("key", OlxConstants.OrganizationKey)))
            .Should().Be(publisherId);
        (await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey)))
            .Should().Be(sourceId);
        (await ContentStoreProbe.ScalarAsync<bool>(connectionString, "SELECT is_registered FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey)))
            .Should().BeTrue();

        clock.Advance(TimeSpan.FromHours(1));
        var replay = await host.SyncedAsync();

        (replay.ContentPublishersRestored + replay.ContentSourcesRestored + replay.ContentPublishersUpdated + replay.ContentSourcesUpdated).Should().Be(0);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Sync_ShouldRestoreOnlyTheRetiredRowOnce_WhenTheRowOfTheOtherTableIsStoredAsRegistered(bool isPublisherRetired, bool isOtherRowStale)
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        await host.SyncedAsync();
        var ids = await IdsAsync(connectionString);
        var (retired, other) = isPublisherRetired
            ? (("content_publishers", OlxConstants.OrganizationKey), ("content_sources", OlxConstants.SourceKey))
            : (("content_sources", OlxConstants.SourceKey), ("content_publishers", OlxConstants.OrganizationKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, $"UPDATE scfd.{retired.Item1} SET is_registered = false WHERE key = @key", ("key", retired.Item2));
        if (isOtherRowStale)
            await ContentStoreProbe.ExecuteAsync(connectionString, $"UPDATE scfd.{other.Item1} SET name = 'Stale name' WHERE key = @key", ("key", other.Item2));
        clock.Advance(TimeSpan.FromHours(1));

        var summary = await host.SyncedAsync();

        var (publisherRestored, sourceRestored) = (summary.ContentPublishersRestored, summary.ContentSourcesRestored);
        (publisherRestored, sourceRestored).Should().Be(isPublisherRetired ? (1, 0) : (0, 1), "only the retired row is restored, and once");
        var otherUpdated = isPublisherRetired ? summary.ContentSourcesUpdated : summary.ContentPublishersUpdated;
        var retiredUpdated = isPublisherRetired ? summary.ContentPublishersUpdated : summary.ContentSourcesUpdated;
        (retiredUpdated, otherUpdated).Should().Be((0, isOtherRowStale ? 1 : 0), "a restoration is no ordinary update, and a stale row beside it is one");
        (summary.ContentPublishersAdded + summary.ContentSourcesAdded + summary.CategoriesAdded + summary.CategoriesUpdated).Should().Be(0);
        (await IdsAsync(connectionString)).Should().Be(ids, "both rows keep their ids and are registered again");
        clock.Advance(TimeSpan.FromHours(1));

        var replay = await host.SyncedAsync();

        (replay.ContentPublishersRestored + replay.ContentSourcesRestored + replay.ContentPublishersUpdated + replay.ContentSourcesUpdated).Should().Be(0);
    }

    [Fact]
    public async Task Sync_ShouldSucceedWithoutFilesOrSql_AndPublishAnEmptySet_WhenNoPackageIsLoaded()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, clock);
        host.Eligible.Publish([Guid.CreateVersion7()]);

        var summary = await host.SyncedAsync();

        summary.Should().BeEquivalentTo(new ContentPackageSyncSummary());
        host.Eligible.Ids.Should().BeEmpty();
        host.Parts.FileStore.Lookups.Should().Be(0);
        host.Parts.FileUploads.Uploads.Should().Be(0);
        host.Parts.Sql.Statements.Should().BeEmpty("a sync with nothing declared opens no transaction and takes no lock");
    }

    [Fact]
    public async Task Sync_ShouldLeaveOneIdentityPerKey_WhenTwoSyncsRunInParallelOnOneDatabase()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var first = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await using var second = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock, first.Parts.Files);

        var summaries = await Task.WhenAll(first.SyncedAsync(), second.SyncedAsync());

        summaries.Sum(summary => summary.ContentPublishersAdded).Should().Be(2);
        summaries.Sum(summary => summary.ContentSourcesAdded).Should().Be(2);
        summaries.Sum(summary => summary.CategoriesAdded).Should().Be(RoutedOlxMembers);
        summaries[0].AcceptedContentSourceIds.Should().BeEquivalentTo(summaries[1].AcceptedContentSourceIds);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(DISTINCT key) FROM scfd.content_publishers")).Should().Be(2);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_publishers")).Should().Be(2);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_sources")).Should().Be(2);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_source_settings")).Should().Be(2);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_source_categories")).Should().Be(RoutedOlxMembers);
    }

    [Fact]
    public async Task Sync_ShouldSeedSettingsOnlyForInsertedSources_AndKeepWhatAnOperatorSet()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        var afishaId = (await host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(repository => repository.GetByKeyAsync(new(AfishaContentPackage.SourceKey))))!.Id;
        await host.RunAsync<IContentSourceSettingsRepository, Result>(async repository =>
        {
            var row = (await repository.GetByContentSourceIdAsync(afishaId))!;
            return await repository.UpdateAsync(row with { ModelProcessingModeType = ModelProcessingModeType.Manual });
        });
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        clock.Advance(TimeSpan.FromHours(1));

        await host.SyncedAsync();

        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        (await host.RunAsync<IContentSourceSettingsRepository, ModelProcessingModeType?>(
            async repository => (await repository.GetByContentSourceIdAsync(afishaId))?.ModelProcessingModeType)).Should().Be(ModelProcessingModeType.Manual);
    }

    [Fact]
    public async Task Sync_ShouldStoreSettingsWithoutResolvingTheHostsDataSession()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock, configure: services =>
            services.AddScoped<IDataSession>(_ => throw new InvalidOperationException("The host session serves another database.")));

        await host.SyncedAsync();

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var plain = await db.ContentSources.AsNoTracking().SingleAsync();
        plain.Settings.Should().BeNull();
        var source = await db.ContentSources.Include(row => row.Settings).SingleAsync();
        var settings = source.Settings.Should().BeOfType<ContentSourceSettingsEntity>().Subject;
        settings.ContentSourceId.Should().Be(plain.Id);
        settings.ContentSource.Should().BeSameAs(source);
    }

    [Fact]
    public async Task Settings_ShouldCompareStoredValuesAndAvoidCycles_WhenBothNavigationsAreLoaded()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        await host.SyncedAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var settings = await db.ContentSourceSettings.SingleAsync();
        var source = settings.ContentSource.Should().BeOfType<ContentSourceEntity>().Subject;
        source.Settings.Should().BeSameAs(settings);

        var unloaded = settings with { ContentSource = null };
        var changed = settings with { RetentionClass = settings.RetentionClass + "-changed" };

        settings.Should().Be(unloaded);
        settings.Should().NotBe(changed);
        settings.GetHashCode().Should().Be(unloaded.GetHashCode());
        settings.GetHashCode().Should().Be(changed.GetHashCode());
        source.GetHashCode().Should().Be((source with { Settings = unloaded }).GetHashCode());
        settings.ToString().Should().Be(settings.Id.ToString());
        source.ToString().Should().NotContain(settings.CapabilityPolicy);
    }

    private static Task<string> IdsAsync(string connectionString) => ContentStoreProbe.ScalarAsync<string>(connectionString, """
        SELECT (SELECT id || ':' || is_registered FROM scfd.content_publishers) || '|' || (SELECT id || ':' || is_registered FROM scfd.content_sources)
        """);
}
