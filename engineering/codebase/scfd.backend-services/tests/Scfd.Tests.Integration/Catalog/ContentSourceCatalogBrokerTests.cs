using AwesomeAssertions;
using Scfd.Tests.Integration.Engine;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Catalog;

/// <summary>The catalog broker over PostgreSQL: the list, the switch by spec state, the boot reconcile.</summary>
public sealed class ContentSourceCatalogBrokerTests
{
    private const string Afisha = "test.afisha", Anons = "test.anons", Caex = "test.caex";

    [Fact]
    public async Task List_ShouldBeEmpty_WhenNoCatalogIsRegistered()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        using var scope = host.Services.CreateScope();

        (await scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>().GetAllAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task List_ShouldMergeEntriesWithRecordsAndStampedContentSources_AsNewOnAndOff()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var stamped = await ContentSourceOfAsync(scope, registration.PipelineId);
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", Afisha), ("id", stamped));
        await CatalogSql.SetAsync(host.ConnectionString, Anons, false);
        var broker = scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>();

        var list = await broker.GetAllAsync();

        list.Select(entry => (entry.Key, entry.Status)).Should().Equal((Afisha, CatalogStatus.On), (Anons, CatalogStatus.Off), (Caex, CatalogStatus.New));
        var afisha = list[0];
        afisha.UpdatedAtUtc.Should().BeNull("a source set up without a record has none to show");
        afisha.ContentSources.Should().ContainSingle().Which.Should().Match<CatalogContentSourceRef>(item => item.ContentSourceId == stamped
            && item.Name == "mstar.uz");
        list[1].Should().Match<CatalogContentSourceModel>(entry => entry.UpdatedBy == "test" && entry.UpdatedAtUtc != null && entry.ContentSources.Count == 0);
        list[2].Should().Match<CatalogContentSourceModel>(entry => entry.UpdatedAtUtc == null && entry.UpdatedBy == null && entry.ContentSources.Count == 0);
    }

    [Fact]
    public async Task Switch_ShouldTurnANewEntryOffWithoutSettingItUp_AndOnAgainBySettingItUp()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);
        catalog.SetUp = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([source]));
        var broker = scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>();

        var off = EngineHost.Data(await broker.SwitchAsync(Caex, false, "operator-key"));

        off.Should().Match<CatalogContentSourceModel>(entry => entry.Status == CatalogStatus.Off && entry.UpdatedBy == "operator-key" && entry.ContentSources.Count == 0);
        catalog.SetUps.Should().BeEmpty("a new entry turned off gets an off record and nothing is set up");

        var on = EngineHost.Data(await broker.SwitchAsync(Caex, true, "subject-7"));

        catalog.SetUps.Should().Equal(new[] { Caex });
        on.Status.Should().Be(CatalogStatus.On);
        on.UpdatedBy.Should().Be("subject-7");
        on.ContentSources.Should().ContainSingle().Which.ContentSourceId.Should().Be(source);
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.content_source_settings WHERE content_source_id=@id", ("id", source))).Should().Be(Caex);
    }

    [Fact]
    public async Task Switch_ShouldSetANewEntryUpWhenTurnedOn_AndKeepItsOwnRecord()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);
        catalog.SetUp = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([source]));
        var broker = scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>();

        var first = EngineHost.Data(await broker.SwitchAsync(Afisha, true, "subject-1"));
        var again = EngineHost.Data(await broker.SwitchAsync(Afisha, true, "subject-2"));

        catalog.SetUps.Should().Equal(new[] { Afisha });
        first.Status.Should().Be(CatalogStatus.On);
        again.Should().BeEquivalentTo(first, "turning on an entry that is on changes nothing, not even who changed it");
    }

    [Fact]
    public async Task Switch_ShouldAnswerConflictAndKeepTheRecord_WhenTheSetUpFails_AndNotFoundForAnUnknownKey()
    {
        var catalog = Catalog();
        catalog.SetUp = _ => Result<CatalogSetUp>.Fail(AppErrorFactory.Validation("Select a publisher."));
        await using var host = await StartAsync(catalog);
        using var scope = host.Services.CreateScope();
        var broker = scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>();

        var failed = await broker.SwitchAsync(Afisha, true, "subject-1");
        var unknown = await broker.SwitchAsync("test.nothing", true, "subject-1");

        var failure = failed.Should().BeOfType<Result<CatalogContentSourceModel>.Failure>().Subject.Error;
        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Be("Select a publisher.");
        unknown.Should().BeOfType<Result<CatalogContentSourceModel>.Failure>().Subject.Error.Type.Should().Be(AppErrorType.NotFound);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.catalog_sources")).Should().Be(0, "a failed set-up leaves the record as it was");
        (await broker.GetAllAsync()).Should().OnlyContain(entry => entry.Status == CatalogStatus.New);
    }

    [Fact]
    public async Task Switch_ShouldSetAnOffEntryUpOnlyWhenNothingWasEverSetUp()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", Anons), ("id", source));
        await CatalogSql.SetAsync(host.ConnectionString, Anons, false);
        await CatalogSql.SetAsync(host.ConnectionString, Caex, false);
        catalog.SetUp = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([]));
        var broker = scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>();

        EngineHost.Data(await broker.SwitchAsync(Anons, true, "subject-1")).Status.Should().Be(CatalogStatus.On);
        catalog.SetUps.Should().BeEmpty("an off entry that has sources resumes as it was");
        EngineHost.Data(await broker.SwitchAsync(Caex, true, "subject-1")).Status.Should().Be(CatalogStatus.On);
        catalog.SetUps.Should().Equal(new[] { Caex }, "an entry turned off while new has nothing to resume, so turning it on sets it up");
    }

    [Fact]
    public async Task Reconcile_ShouldStampExistingContentSourcesAndRecordThemOn_WithoutChangingARecord_AndBeIdempotent()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var first = await host.RegisterAsync();
        var second = await host.RegisterAsync(host: "anons.uz");
        var third = await host.RegisterAsync(host: "caex.uz");
        var byHand = await host.RegisterAsync(host: "by-hand.example");
        using var scope = host.Services.CreateScope();
        var sources = new[]
        {
            await ContentSourceOfAsync(scope, first.PipelineId), await ContentSourceOfAsync(scope, second.PipelineId), await ContentSourceOfAsync(scope, third.PipelineId),
        };
        catalog.Links = [new(Afisha, sources[0]), new(Anons, sources[1]), new(Caex, sources[2]), new(Caex, sources[2])];
        await CatalogSql.SetAsync(host.ConnectionString, Anons, false);

        await host.Services.ReconcileScfdContentSourceCatalogAsync(sources, CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || '=' || coalesce(catalog_key,'-'), ',' ORDER BY key) FROM scfd.content_source_settings JOIN scfd.content_sources ON content_sources.id = content_source_settings.content_source_id"))
            .Should().Be("anons_uz_source=test.anons,by_hand_example_source=-,caex_uz_source=test.caex,mstar_uz_source=test.afisha");
        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("test.afisha:true:existing,test.anons:false:test,test.caex:true:existing", "an existing record, the off one included, never changes");

        var recorded = await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources");

        await host.Services.ReconcileScfdContentSourceCatalogAsync(sources, CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources")).Should().Be(recorded);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings WHERE catalog_key IS NOT NULL")).Should().Be(3);
        using var again = host.Services.CreateScope();
        var list = await again.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>().GetAllAsync();

        list.Select(entry => (entry.Key, entry.Status)).Should().Equal((Afisha, CatalogStatus.On), (Anons, CatalogStatus.Off), (Caex, CatalogStatus.On));
        byHand.PipelineId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Reconcile_ShouldRecordAnAcceptedSourcesKeyNoCatalogOffersAsOffUnregistered_KeepAnExistingRecord_AndBeIdempotent()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var gone = await host.RegisterAsync(host: "gone.example");
        var kept = await host.RegisterAsync(host: "kept.example");
        var offered = await host.RegisterAsync(host: "anons.uz");
        using var scope = host.Services.CreateScope();
        var sources = new[]
        {
            await ContentSourceOfAsync(scope, gone.PipelineId), await ContentSourceOfAsync(scope, kept.PipelineId), await ContentSourceOfAsync(scope, offered.PipelineId),
        };
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key='test.gone' WHERE content_source_id=@id", ("id", sources[0]));
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key='test.kept' WHERE content_source_id=@id", ("id", sources[1]));
        await CatalogSql.SetAsync(host.ConnectionString, "test.kept", true);
        catalog.Links = [new(Anons, sources[2])];

        await host.Services.ReconcileScfdContentSourceCatalogAsync(sources, CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("test.anons:true:existing,test.gone:false:unregistered,test.kept:true:test",
                "an accepted source's key no catalog offers is off, an offered one is on, and an existing record never changes");
        (await host.ScalarAsync<bool>("SELECT NOT is_turned_on FROM scfd.catalog_sources WHERE key='test.gone'")).Should().BeTrue();

        var recorded = await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources");

        await host.Services.ReconcileScfdContentSourceCatalogAsync(sources, CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources")).Should().Be(recorded);
    }

    [Fact]
    public async Task Reconcile_ShouldStampAndRecordOnlyAcceptedContentSources_AndLeaveAnAbsentSourcesKeyWithoutASwitch()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var accepted = await host.RegisterAsync(host: "accepted.example");
        var unoffered = await host.RegisterAsync(host: "unoffered.example");
        var offered = await host.RegisterAsync(host: "offered.example");
        var operated = await host.RegisterAsync(host: "operated.example");
        var unstamped = await host.RegisterAsync(host: "unstamped.example");
        using var scope = host.Services.CreateScope();
        var live = await ContentSourceOfAsync(scope, accepted.PipelineId);
        var absent = new[]
        {
            await ContentSourceOfAsync(scope, unoffered.PipelineId), await ContentSourceOfAsync(scope, offered.PipelineId),
            await ContentSourceOfAsync(scope, operated.PipelineId), await ContentSourceOfAsync(scope, unstamped.PipelineId),
        };
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key='test.gone' WHERE content_source_id=@id", ("id", absent[0]));
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", Afisha), ("id", absent[1]));
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", Caex), ("id", absent[2]));
        await CatalogSql.SetAsync(host.ConnectionString, Caex, false);
        catalog.Links = [new(Anons, live), new(Afisha, absent[1]), new(Caex, absent[3])];
        var before = await host.ScalarAsync<string>(AbsentRows, ("ids", absent));

        await host.Services.ReconcileScfdContentSourceCatalogAsync([live], CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("test.anons:true:existing,test.caex:false:test",
                "the accepted source's key is recorded, the operator's switch is kept, and an absent source's keys get none");
        (await host.ScalarAsync<string>(AbsentRows, ("ids", absent))).Should().Be(before, "no stamp or row of a source this host did not load changes");
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.content_source_settings WHERE content_source_id=@id", ("id", live))).Should().Be(Anons);

        var recorded = await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources");

        await host.Services.ReconcileScfdContentSourceCatalogAsync([live], CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources")).Should().Be(recorded);
        (await host.ScalarAsync<string>(AbsentRows, ("ids", absent))).Should().Be(before);
    }

    [Fact]
    public async Task Reconcile_ShouldRecordAKeyAnAcceptedAndAnAbsentSourceCarry_AndDoNothingForAnEmptyList()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var accepted = await host.RegisterAsync(host: "accepted.example");
        var absent = await host.RegisterAsync(host: "absent.example");
        using var scope = host.Services.CreateScope();
        var live = await ContentSourceOfAsync(scope, accepted.PipelineId);
        var away = await ContentSourceOfAsync(scope, absent.PipelineId);
        catalog.Links = [new(Afisha, live), new(Afisha, away)];

        await host.Services.ReconcileScfdContentSourceCatalogAsync([], CancellationToken.None);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.catalog_sources")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings WHERE catalog_key IS NOT NULL")).Should().Be(0, "an empty list stamps nothing");

        await host.Services.ReconcileScfdContentSourceCatalogAsync([live], CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',') FROM scfd.catalog_sources"))
            .Should().Be("test.afisha:true:existing");
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.content_source_settings WHERE content_source_id=@id", ("id", live))).Should().Be(Afisha);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings WHERE content_source_id=@id AND catalog_key IS NULL", ("id", away)))
            .Should().Be(1, "the absent source stays unstamped though the catalog finds it");
    }

    private const string AbsentRows = """
        SELECT string_agg(content_source_id::text || '=' || coalesce(catalog_key,'-') || '@' || updated_at::text, ',' ORDER BY content_source_id)
        FROM scfd.content_source_settings WHERE content_source_id=ANY(@ids)
        """;

    private static TestCatalog Catalog()
    {
        return new("test", TestCatalog.Entry(Afisha, "Afisha"), TestCatalog.Entry(Anons, "ANONS"), TestCatalog.Entry(Caex, "CAEx"));
    }

    private static Task<EngineHost> StartAsync(IContentSourceCatalog catalog)
    {
        return EngineHost.StartAsync(services =>
        {
            services.AddScfdContentSources();
            services.AddSingleton(catalog);
        });
    }

    private static async Task<Guid> ContentSourceOfAsync(IServiceScope scope, Guid pipelineId)
    {
        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId)).ContentSourceId;
    }
}
