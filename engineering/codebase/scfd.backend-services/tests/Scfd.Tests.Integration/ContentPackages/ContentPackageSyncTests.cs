using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Sessions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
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

/// <summary>The OLX and Afisha startup sync on Postgres: first run, replay, changes, returns and settings.</summary>
public sealed class ContentPackageSyncTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    private const int RoutedOlxMembers = 917;

    [Fact]
    public async Task Sync_ShouldInsertOlxAndAfishaWithSettingsAndOneCategoryPerOlxMember_OnTheFirstRun()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);

        var summary = await host.SyncedAsync();

        summary.ContentPublishersAdded.Should().Be(2);
        summary.ContentSourcesAdded.Should().Be(2);
        summary.CategoriesAdded.Should().Be(RoutedOlxMembers);
        (summary.ContentPublishersUpdated + summary.ContentSourcesUpdated + summary.CategoriesUpdated).Should().Be(0);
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
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_source_categories WHERE content_source_id = @id", ("id", olx.Id)))
            .Should().Be(RoutedOlxMembers);
    }

    [Fact]
    public async Task Sync_ShouldSyncThePackageOnce_WhenTheSameInstanceIsRegisteredTwice()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var package = PackageSamples.Package(
            [PackageSamples.Publisher("twice_publisher", "Twice")], [PackageSamples.Source("twice_site", "twice_publisher")]);
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(package).AddSingleton(package));

        var summary = await host.SyncedAsync();

        summary.ContentPublishersAdded.Should().Be(1);
        summary.ContentSourcesAdded.Should().Be(1);
    }

    [Fact]
    public async Task Sync_ShouldAddEachCategoryOnce_WhenOnePackageListsTheSameBindingTwice()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var binding = ContentSourceCategoryBinding.Of<OlxExternalCategoryType>(new ContentSourceKey(OlxConstants.SourceKey), "olx_uz_categories");
        var repeated = OlxContentPackage.Declaration with { CategoryBindings = [binding, binding] };
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(repeated));

        var summary = await host.SyncedAsync();

        summary.CategoriesAdded.Should().Be(RoutedOlxMembers);
    }

    [Fact]
    public async Task Sync_ShouldWriteNothingAndKeepEveryRowColumnForColumn_WhenNothingChangedSinceTheLastRun()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        var first = await host.SyncedAsync();
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        var replay = await host.SyncedAsync();

        replay.Should().BeEquivalentTo(new ContentPackageSyncSummary { AcceptedContentSourceIds = first.AcceptedContentSourceIds });
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldUpdateOnlyThePublisher_WhenItsStoredNameDiffersFromTheDeclaredOne()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = 'Old OLX name' WHERE key = @key",
            ("key", OlxConstants.OrganizationKey));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        var summary = await host.SyncedAsync();

        summary.ContentPublishersUpdated.Should().Be(1);
        (summary.ContentPublishersAdded + summary.ContentSourcesAdded + summary.ContentSourcesUpdated + summary.CategoriesAdded
            + summary.CategoriesUpdated).Should().Be(0);
        var after = await ContentStoreProbe.AllRowsAsync(connectionString);
        after.Except(before).Should().ContainSingle().Which.Should().StartWith("content_publishers|");
        before.Except(after).Should().ContainSingle().Which.Should().StartWith("content_publishers|");
    }

    [Fact]
    public async Task Sync_ShouldUpdateOnlyTheCategoryRoute_WhenItsStoredRouteDiffersFromTheDeclaredOne()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        var id = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1");
        var route = await ContentStoreProbe.ScalarAsync<string>(connectionString, "SELECT route FROM scfd.content_source_categories WHERE id = @id", ("id", id));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_source_categories SET route = '/stale-route/' WHERE id = @id", ("id", id));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        var existing = RepositoryRows.Publisher(OlxConstants.OrganizationKey);
        await host.StorePublisherAsync(existing);

        var summary = await host.SyncedAsync();

        summary.ContentPublishersAdded.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        await using var verify = host.Services.CreateAsyncScope();
        var stored = verify.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var sources = await verify.ServiceProvider.GetRequiredService<IContentSourceRepository>().GetAllAsync();
        (await stored.GetByKeyAsync(existing.Key))!.Id.Should().Be(existing.Id);
        sources.Single(source => source.Key.Value == OlxConstants.SourceKey).ContentPublisherId.Should().Be(existing.Id);
        var afisha = await stored.GetByKeyAsync(new(AfishaContentPackage.OrganizationKey));
        afisha.Should().NotBeNull();
        sources.Single(source => source.Key.Value == AfishaContentPackage.SourceKey).ContentPublisherId.Should().Be(afisha!.Id);
    }

    [Fact]
    public async Task Sync_ShouldUseAnUnchangedSourceAsTheParentOfANewCategory()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        var sourceId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "DELETE FROM scfd.content_source_categories WHERE id = (SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1)");
        var sourcesBefore = (await ContentStoreProbe.AllRowsAsync(connectionString)).Where(row => row.StartsWith("content_sources|")).ToArray();
        _clock.Advance(TimeSpan.FromHours(1));

        var summary = await host.SyncedAsync();

        summary.CategoriesAdded.Should().Be(1);
        (summary.ContentSourcesAdded + summary.ContentSourcesUpdated).Should().Be(0);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Where(row => row.StartsWith("content_sources|")).Should().Equal(sourcesBefore);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_source_categories WHERE content_source_id = @id", ("id", sourceId)))
            .Should().Be(RoutedOlxMembers);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Sync_ShouldUpdateOnlyTheStaleRowsOnce_AndRunTheSameSourceAgain_WhenAPackageReturns(bool isPublisherStale, bool isSourceStale)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        SyncHost first;
        await using (first = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock))
            await first.SyncedAsync();

        var ids = await OlxIdsAsync(connectionString);
        var sourceId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey));
        if (isPublisherStale)
            await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = 'Stale name' WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        if (isSourceStale)
            await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET name = 'Stale name' WHERE key = @key", ("key", OlxConstants.SourceKey));
        var stale = await ContentStoreProbe.AllRowVersionsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        await using (var without = await SyncHost.StartAsync(connectionString, olx: false, afisha: true, _clock, first.Parts.Files))
        {
            await without.SyncedAsync();

            without.Eligible.Ids.Should().ContainSingle().Which.Should().NotBe(sourceId, "the absent source cannot run on this host");
            (await ContentStoreProbe.AllRowVersionsAsync(connectionString)).Should().Contain(stale, "no row of the absent package is written");
        }

        _clock.Advance(TimeSpan.FromHours(1));
        await using var returned = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, first.Parts.Files);

        var summary = await returned.SyncedAsync();

        (summary.ContentPublishersUpdated, summary.ContentSourcesUpdated).Should().Be((isPublisherStale ? 1 : 0, isSourceStale ? 1 : 0));
        (summary.ContentPublishersAdded + summary.ContentSourcesAdded + summary.CategoriesAdded + summary.CategoriesUpdated).Should().Be(0);
        (await OlxIdsAsync(connectionString)).Should().Be(ids, "both rows keep their ids");
        returned.Eligible.Ids.Should().Equal([sourceId]);
        var updated = await ContentStoreProbe.AllRowVersionsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        var replay = await returned.SyncedAsync();

        (replay.ContentPublishersUpdated + replay.ContentSourcesUpdated).Should().Be(0);
        (await ContentStoreProbe.AllRowVersionsAsync(connectionString)).Should().Equal(updated);
    }

    [Fact]
    public async Task Sync_ShouldSucceedWithoutFilesOrSql_AndPublishAnEmptySet_WhenNoPackageIsLoaded()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock);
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var first = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await using var second = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock, first.Parts.Files);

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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        var afishaId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", AfishaContentPackage.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.content_source_settings SET catalog_key = 'test.operator' WHERE content_source_id = @id", ("id", afishaId));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        await host.SyncedAsync();

        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        (await host.RunAsync<IContentSourceSettingsRepository, string?>(
            async repository => (await repository.GetByContentSourceIdAsync(afishaId))?.CatalogKey)).Should().Be("test.operator");
    }

    [Fact]
    public async Task Sync_ShouldStoreSettingsWithoutResolvingTheHostsDataSession()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, configure: services =>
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
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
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

    [Fact]
    public async Task Sync_ShouldClearALostRouteAndGiveItToAnotherMember_WhenTheDeclarationMovesIt()
    {
        var key = new ContentSourceKey("moved_site");
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using (var first = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(MovedPackage(ContentSourceCategoryBinding.Of<RoutedCategoryType>(key, "moved_categories")))))
            await first.SyncedAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(MovedPackage(ContentSourceCategoryBinding.Of<MovedCategoryType>(key, "moved_categories"))));

        var summary = await host.SyncedAsync();

        summary.CategoriesUpdated.Should().Be(2);
        (await RoutesAsync(connectionString)).Should().Be("fruit:/stalls/,stalls:-");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        await host.SyncedAsync();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldRefuseAnotherCategorySetForASource_AndWriteNothing()
    {
        var key = new ContentSourceKey("moved_site");
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using (var first = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(MovedPackage(ContentSourceCategoryBinding.Of<RoutedCategoryType>(key, "moved_categories")))))
            await first.SyncedAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(MovedPackage(ContentSourceCategoryBinding.Of<MovedCategoryType>(key, "other_categories"))));
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        error.ContentSourceKey.Should().Be(key);
        error.Failures.OfType<IndexedRangeWriteFailureModel>().Select(failure => failure.Error).Should().AllBeOfType<ValidationError>()
            .And.AllSatisfy(failure => ((ValidationError)failure).Failures.Should().ContainSingle(field => field.Code == "CategorySetChanged"));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldRecordTheCategorySetOnce_WhenStoredRowsHoldNone()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_source_categories SET category_set_key = NULL");

        var summary = await host.SyncedAsync();

        summary.CategoriesUpdated.Should().Be(RoutedOlxMembers);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString,
            "SELECT count(*) FROM scfd.content_source_categories WHERE category_set_key = 'olx_uz_categories'")).Should().Be(RoutedOlxMembers);
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        await host.SyncedAsync();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldStoreOneRowPerValue_WhenTheEnumHoldsAnAliasMember()
    {
        var binding = ContentSourceCategoryBinding.Of<AliasedCategoryType>(new ContentSourceKey("alias_site"), "alias_categories");
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(MovedPackage(binding)));

        var summary = await host.SyncedAsync();

        summary.CategoriesAdded.Should().Be(2);
        (await RoutesAsync(connectionString)).Should().MatchRegex("^fruits?:/fruit/,stalls:/stalls/$");
        var read = await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(
            repository => repository.GetAllAsync());
        read.Cast<ContentSourceCategoryEntity<AliasedCategoryType>>().Select(category => category.External)
            .Should().BeEquivalentTo([AliasedCategoryType.Stalls, AliasedCategoryType.Fruit]);
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        (await host.SyncedAsync()).CategoriesAdded.Should().Be(0);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldStoreAnUnroutedMemberWithoutARoute_AndLeaveOutARetiredOne()
    {
        var binding = ContentSourceCategoryBinding.Of<PartlyRoutedCategoryType>(new ContentSourceKey("partly_site"), "partly_categories");
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(MovedPackage(binding)));

        var summary = await host.SyncedAsync();

        summary.CategoriesAdded.Should().Be(3);
        // A retired member that still declares its route keeps a row; one without a route gets none.
        (await RoutesAsync(connectionString)).Should().Be("former:/fruit/,stalls:/stalls/,unlisted:-");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        (await host.SyncedAsync()).CategoriesUpdated.Should().Be(0);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    /// <summary>A member with a second name for the same value.</summary>
    public enum AliasedCategoryType
    {
        [EnumRoute("/stalls/")]
        Stalls,

        [EnumRoute("/fruit/")]
        Fruit,

        Fruits = Fruit,
    }

    /// <summary>A routed member, one without a route and two retired ones, one of them with a route.</summary>
    public enum PartlyRoutedCategoryType
    {
        [EnumRoute("/stalls/")]
        Stalls,

        Unlisted,

        [Retired]
        Closed,

        [Retired]
        [EnumRoute("/fruit/")]
        Former,
    }

    /// <summary>One source's members before the move: each with its own route.</summary>
    public enum RoutedCategoryType
    {
        [EnumRoute("/stalls/")]
        Stalls,

        [EnumRoute("/fruit/")]
        Fruit,
    }

    /// <summary>The same members after it: the first lost its route, which the second took.</summary>
    public enum MovedCategoryType
    {
        Stalls,

        [EnumRoute("/stalls/")]
        Fruit,
    }

    private static ContentPackageDeclaration MovedPackage(ContentSourceCategoryBinding binding)
    {
        return PackageSamples.Package(
            [PackageSamples.Publisher("moved", "Moved")], [PackageSamples.Source(binding.ContentSourceKey.Value, "moved")], [binding]);
    }

    private static Task<string> RoutesAsync(string connectionString)
    {
        return ContentStoreProbe.ScalarAsync<string>(connectionString,
            "SELECT string_agg(external_key || ':' || COALESCE(route, '-'), ',' ORDER BY external_key) FROM scfd.content_source_categories");
    }

    private static Task<string> OlxIdsAsync(string connectionString)
    {
        return ContentStoreProbe.ScalarAsync<string>(connectionString,
            "SELECT (SELECT id FROM scfd.content_publishers WHERE key = @publisher) || '|' || (SELECT id FROM scfd.content_sources WHERE key = @source)",
            ("publisher", OlxConstants.OrganizationKey), ("source", OlxConstants.SourceKey));
    }
}
