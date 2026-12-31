using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Integration.Catalog;

/// <summary>The Ocharo and marketplace catalogs over a real store: setup stamps <c>catalog_key</c>.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class ContentSourceCatalogSetupTests
{
    [Fact]
    public async Task OcharoSetup_ShouldStampEveryContentSourceAndTurnOnEveryEntry_AndARepeatChangesNoRecord()
    {
        await using var host = await StartAsync();
        var setup = (await host.Scoped<OcharoContentSourceProvisioner>().EnsureAsync()).ValueOrThrow();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.afisha.uz/%' AND catalog_key IS NULL")).Should().Be(0);
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.afisha.uz/%'")).Should().Be("ocharo.afisha");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.olx.uz/%' AND catalog_key IS NOT NULL"))
            .Should().Be(0, "the sync stored the OLX source, and an Ocharo setup leaves it alone");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.catalog_sources WHERE is_turned_on AND updated_by='setup'"))
            .Should().Be(setup.ContentSources.Select(row => row.ContentPublisherId).Distinct().Count(), "one on record per entry setup set up");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.catalog_sources")).Should().BeLessThan(57, "an entry nothing of which setup ran has no record");

        var records = await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources");

        (await host.Scoped<OcharoContentSourceProvisioner>().EnsureAsync()).ValueOrThrow();

        (await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources")).Should().Be(records);
    }

    [Fact]
    public async Task OcharoSetup_ShouldSkipAnOffPublisherWhenItNamesNone_AndTurnItOnWhenItNamesIt()
    {
        await using var host = await StartAsync();
        await host.Scoped<PostgresContentSourceCatalogRepository>().SetAsync("ocharo.afisha", false, "subject-1");
        var planned = (await host.Scoped<IRegistrationBroker>().GetAllPipelinesAsync()).ValueOrThrow();

        var bulk = (await host.Scoped<OcharoContentSourceProvisioner>().EnsureAsync()).ValueOrThrow();

        bulk.Skipped.Should().Equal("ocharo.afisha");
        bulk.ContentSources.Should().NotContain(row => row.ContentPublisherId == "afisha");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.afisha.uz/%' AND catalog_key IS NOT NULL"))
            .Should().Be(0, "the sync stored the source, and a bulk setup that skips its entry stamps nothing");
        (await host.Scoped<IRegistrationBroker>().GetAllPipelinesAsync()).ValueOrThrow().Should().BeEquivalentTo(planned, "a skipped entry's setup touches no pipeline");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(0, "a skipped entry gets no subscription");
        (await host.ScalarAsync<bool>("SELECT is_turned_on FROM scfd.catalog_sources WHERE key='ocharo.afisha'")).Should().BeFalse("a bulk setup never turns it back on");

        var named = (await host.Scoped<OcharoContentSourceProvisioner>().EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();

        named.Skipped.Should().BeEmpty();
        named.ContentSources.Should().NotBeEmpty();
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.afisha.uz/%'")).Should().Be("ocharo.afisha");
        (await host.ScalarAsync<string>("SELECT is_turned_on || ':' || updated_by FROM scfd.catalog_sources WHERE key='ocharo.afisha'")).Should().Be("true:setup");
    }

    [Fact]
    public async Task BootReconcile_ShouldStampExistingContentSourcesAndRecordThemOn_LeaveAnOffRecordOff_AndChangeNothingOnARerun()
    {
        await using var host = await StartAsync();
        var scope = host.Scope;
        var before = new OcharoContentSourceProvisioner(scope.ServiceProvider.GetRequiredService<IRegistrationBroker>(),
            scope.ServiceProvider.GetRequiredService<EligibleContentSources>(), scope.ServiceProvider.GetRequiredService<IContentSourceModeService>(),
            scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>(), scope.ServiceProvider.GetRequiredService<IDeliveryBroker>(),
            scope.ServiceProvider.GetServices<PipelinePlanDeclaration>(), scope.ServiceProvider.GetRequiredService<IValidator<OcharoSetupRequest>>());
        (await before.EnsureAsync()).ValueOrThrow();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings WHERE catalog_key IS NOT NULL")).Should().Be(0, "a source set up before the catalog carries no key");

        await host.Scoped<PostgresContentSourceCatalogRepository>().SetAsync("ocharo.anons", false, "subject-1");
        var accepted = await host.ScalarAsync<Guid[]>("SELECT array_agg(id) FROM scfd.content_sources");

        await host.Provider.ReconcileScfdContentSourceCatalogAsync(accepted, CancellationToken.None);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.afisha.uz/%' AND catalog_key IS NULL")).Should().Be(0, "every collectible channel's host is matched");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.olx.uz/%' AND catalog_key IS NOT NULL")).Should().Be(0, "Ocharo setup sets up no OLX source");
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.afisha.uz/%'")).Should().Be("ocharo.afisha");
        (await host.ScalarAsync<string>("SELECT is_turned_on || ':' || updated_by FROM scfd.catalog_sources WHERE key='ocharo.afisha'")).Should().Be("true:existing");
        (await host.ScalarAsync<string>("SELECT is_turned_on || ':' || updated_by FROM scfd.catalog_sources WHERE key='ocharo.anons'")).Should().Be("false:subject-1",
            "an existing record never changes");

        var state = await host.ScalarAsync<string>("""
            SELECT (SELECT string_agg(key || is_turned_on || updated_by || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources)
                || '|' || (SELECT string_agg(key || coalesce(catalog_key,'-'), ',' ORDER BY content_sources.id) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id)
            """);

        await host.Provider.ReconcileScfdContentSourceCatalogAsync(accepted, CancellationToken.None);

        (await host.ScalarAsync<string>("""
            SELECT (SELECT string_agg(key || is_turned_on || updated_by || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources)
                || '|' || (SELECT string_agg(key || coalesce(catalog_key,'-'), ',' ORDER BY content_sources.id) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id)
            """)).Should().Be(state, "a rerun changes nothing");

        var list = await host.Scoped<ContentSourceCatalogBroker>().GetAllAsync();

        list.Select(entry => entry.Key).Should().NotContain("ocharo.anons", "Anons is not registered, so no catalog offers its entry");
        list.Single(entry => entry.Key == "ocharo.afisha").Status.Should().Be(CatalogStatus.On);
    }

    [Fact]
    public async Task TurningOnANewOcharoEntry_ShouldSetItUpWithSchedulesAndModelProcessingOff()
    {
        await using var host = await StartAsync();
        var broker = host.Scoped<ContentSourceCatalogBroker>();
        (await broker.GetAllAsync()).Select(entry => entry.Key).Should().Equal("ocharo.afisha", "marketplace.olx_uz");
        (await broker.GetAllAsync()).Should().OnlyContain(entry => entry.Status == CatalogStatus.New, "a fresh instance starts with every entry new");

        var on = (await broker.SwitchAsync("ocharo.afisha", true, "subject-1")).ValueOrThrow();

        on.Status.Should().Be(CatalogStatus.On);
        (on.UpdatedBy, on.ContentSources.Count).Should().Be(("subject-1", 1));
        var registry = host.Scoped<IRegistrationBroker>();
        var sources = (await registry.GetAllContentSourcesAsync()).ValueOrThrow();

        var stamped = sources.Where(source => source.CatalogKey is not null).ToArray();

        stamped.Select(source => source.Url.AbsoluteUri).Should().BeEquivalentTo(new[] { "https://www.afisha.uz/" }, "Afisha's Instagram channel is not registered");
        stamped.Should().OnlyContain(source => source.CatalogKey == "ocharo.afisha" && source.IsTurnedOn
            && source.ModelProcessingModeType == ModelProcessingModeType.Off);
        sources.Single(source => source.Url.AbsoluteUri == "https://www.olx.uz/").CatalogKey.Should().BeNull("the sync stored the OLX source, and this entry leaves it alone");

        var pipelines = (await registry.GetAllPipelinesAsync()).ValueOrThrow();

        pipelines.Should().NotBeEmpty();
        pipelines.SelectMany(pipeline => pipeline.Schedules).Should().OnlyContain(schedule => !schedule.IsEnabled, "the source reads Manual until its schedules are switched on");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings WHERE catalog_key IS NOT NULL")).Should().Be(1, "only the entry's own registered hosts are set up");
    }

    [Fact]
    public async Task TurningOnANewMarketplaceEntry_ShouldSetUpOnlyThatSiteInEveryProfileThatListsIt()
    {
        await using var host = await StartAsync();
        var broker = host.Scoped<ContentSourceCatalogBroker>();

        var on = (await broker.SwitchAsync("marketplace.olx_uz", true, "subject-2")).ValueOrThrow();

        on.Status.Should().Be(CatalogStatus.On);
        on.ContentSources.Should().ContainSingle("OLX is listed by the Haven and the Listings profiles, and one pool holds one OLX source");
        var registry = host.Scoped<IRegistrationBroker>();
        var pipelineCounts = new List<int>();
        foreach (var created in on.ContentSources)
        {
            var source = (await registry.GetContentSourceAsync(created.ContentSourceId)).ValueOrThrow();

            (source.Url.IdnHost, source.CatalogKey, source.ModelProcessingModeType).Should().Be(("www.olx.uz", "marketplace.olx_uz", ModelProcessingModeType.Off));

            var pipelines = (await registry.GetAllPipelinesAsync()).ValueOrThrow();

            pipelines.Should().OnlyContain(pipeline => pipeline.Schedules.All(schedule => !schedule.IsEnabled));
            pipelines.Where(pipeline => pipeline.ContentSourceId != source.Id).Should()
                .OnlyContain(pipeline => pipeline.TargetKey != null, "the startup sync's planned targets are the only other pipelines");
            pipelineCounts.Add(pipelines.Count(pipeline => pipeline.ContentSourceId == source.Id));
        }

        pipelineCounts.Should().Equal([7], "OLX's three Haven and seven Listings searches share the one source, and three of them name the same address as a Listings search, so one pipeline per source and address makes seven; none of the other sites' are there");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.api_keys")).Should().Be(0, "a catalog set-up issues no key");
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldSetUpTheRegisteredSiteOnly_StampItAndTurnItOn()
    {
        await using var host = await StartAsync();

        var setup = (await host.Scoped<MarketplaceProvisioner>().EnsureAsync(MarketplaceProfiles.Haven)).ValueOrThrow();

        setup.Searches.Select(search => search.Key).Should().Equal("apartments-rent", "houses-rent", "daily-rent");
        (await host.ScalarAsync<string>("SELECT string_agg(catalog_key, ',' ORDER BY catalog_key) FROM scfd.content_source_settings")).Should().Be("marketplace.olx_uz");
        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("marketplace.olx_uz:true:setup");
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldStampAndTurnOnEverySiteItIsGiven_AndSkipAnOffSiteForAProfile()
    {
        await using var host = await StartAsync(everyMarketplaceSite: true);
        await host.Scoped<PostgresContentSourceCatalogRepository>().SetAsync("marketplace.olx_uz", false, "subject-1");

        var setup = (await host.Scoped<MarketplaceProvisioner>().EnsureAsync(MarketplaceProfiles.Haven)).ValueOrThrow();

        setup.Skipped.Should().Equal("marketplace.olx_uz");
        setup.Searches.Should().NotContain(search => search.Key.EndsWith("-rent", StringComparison.Ordinal) && search.Url.Contains("olx.uz", StringComparison.Ordinal));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id WHERE url LIKE 'https://www.olx.uz/%' AND catalog_key IS NOT NULL"))
            .Should().Be(0, "the sync stored the OLX source, and a profile setup that skips its site stamps nothing");
        (await host.ScalarAsync<string>("SELECT string_agg(catalog_key, ',' ORDER BY catalog_key) FROM scfd.content_source_settings"))
            .Should().Be("marketplace.birbir_uz,marketplace.birbir_uz,marketplace.domtut_uz,marketplace.joymee_uz");
        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("marketplace.birbir_uz:true:setup,marketplace.domtut_uz:true:setup,marketplace.joymee_uz:true:setup,marketplace.olx_uz:false:subject-1");
    }

    private static async Task<CatalogHost> StartAsync(bool everyMarketplaceSite = false)
    {
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdContentSources();
        services.AddOcharoEventContentSources().AddAfishaContentPackage();
        services.AddScfdListingContentSources();
        if (everyMarketplaceSite)
            services.UseEveryMarketplaceSite();
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("catalog-fixture");

        return new CatalogHost(provider, provider.CreateAsyncScope(), database);
    }

    private sealed class CatalogHost(
        ServiceProvider provider,
        AsyncServiceScope scope,
        TestDatabase database) : IAsyncDisposable
    {
        internal ServiceProvider Provider { get; } = provider;

        internal AsyncServiceScope Scope { get; } = scope;

        internal T Scoped<T>() where T : notnull => Scope.ServiceProvider.GetRequiredService<T>();

        internal async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        public async ValueTask DisposeAsync()
        {
            await Scope.DisposeAsync();
            await Provider.DisposeAsync();
            await database.DisposeAsync();
        }
    }
}
