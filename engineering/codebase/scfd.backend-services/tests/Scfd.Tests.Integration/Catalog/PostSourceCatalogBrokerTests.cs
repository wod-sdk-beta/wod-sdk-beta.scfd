using AwesomeAssertions;
using Scfd.Tests.Integration.Engine;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Catalog;

/// <summary>The catalog broker over PostgreSQL: the list merges entries with records and stamped sources, a switch follows the
/// spec's states, and the boot reconcile keeps existing sources on.</summary>
public sealed class PostSourceCatalogBrokerTests
{
    private const string Afisha = "test.afisha", Anons = "test.anons", Caex = "test.caex";

    [Fact]
    public async Task List_ShouldBeEmpty_WhenNoCatalogIsRegistered()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdPostSources());
        using var scope = host.Services.CreateScope();

        (await scope.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>().ListAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task List_ShouldMergeEntriesWithRecordsAndStampedPostSources_AsNewOnAndOff()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var stamped = await PostSourceOfAsync(scope, registration.PipelineId);
        await host.ExecuteAsync("UPDATE scfd.post_sources SET catalog_key=@key WHERE id=@id", ("key", Afisha), ("id", stamped));
        await CatalogSql.SetAsync(host.ConnectionString, Anons, false);
        var broker = scope.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>();

        var list = await broker.ListAsync();

        list.Select(entry => (entry.Key, entry.Status)).Should().Equal((Afisha, CatalogStatus.On), (Anons, CatalogStatus.Off), (Caex, CatalogStatus.New));
        var afisha = list[0];
        afisha.UpdatedAtUtc.Should().BeNull("a source set up without a record has none to show");
        afisha.PostSources.Should().ContainSingle().Which.Should().Match<CatalogPostSourceRef>(item => item.PostSourceId == stamped
            && item.Name == "mstar.uz");
        list[1].Should().Match<CatalogPostSourceModel>(entry => entry.UpdatedBy == "test" && entry.UpdatedAtUtc != null && entry.PostSources.Count == 0);
        list[2].Should().Match<CatalogPostSourceModel>(entry => entry.UpdatedAtUtc == null && entry.UpdatedBy == null && entry.PostSources.Count == 0);
    }

    [Fact]
    public async Task Switch_ShouldTurnANewEntryOffWithoutSettingItUp_AndOnAgainBySettingItUp()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var source = await PostSourceOfAsync(scope, registration.PipelineId);
        catalog.SetUp = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([source]));
        var broker = scope.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>();

        var off = EngineHost.Data(await broker.SwitchAsync(Caex, false, "operator-key"));

        off.Should().Match<CatalogPostSourceModel>(entry => entry.Status == CatalogStatus.Off && entry.UpdatedBy == "operator-key" && entry.PostSources.Count == 0);
        catalog.SetUps.Should().BeEmpty("a new entry turned off gets an off record and nothing is set up");

        var on = EngineHost.Data(await broker.SwitchAsync(Caex, true, "subject-7"));

        catalog.SetUps.Should().Equal(new[] { Caex });
        on.Status.Should().Be(CatalogStatus.On);
        on.UpdatedBy.Should().Be("subject-7");
        on.PostSources.Should().ContainSingle().Which.PostSourceId.Should().Be(source);
        (await host.ScalarAsync<string>("SELECT catalog_key FROM scfd.post_sources WHERE id=@id", ("id", source))).Should().Be(Caex);
    }

    [Fact]
    public async Task Switch_ShouldSetANewEntryUpWhenTurnedOn_AndKeepItsOwnRecord()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var source = await PostSourceOfAsync(scope, registration.PipelineId);
        catalog.SetUp = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([source]));
        var broker = scope.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>();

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
        var broker = scope.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>();

        var failed = await broker.SwitchAsync(Afisha, true, "subject-1");
        var unknown = await broker.SwitchAsync("test.nothing", true, "subject-1");

        var failure = failed.Should().BeOfType<Result<CatalogPostSourceModel>.Failure>().Subject.Error;
        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Be("Select a publisher.");
        unknown.Should().BeOfType<Result<CatalogPostSourceModel>.Failure>().Subject.Error.Type.Should().Be(AppErrorType.NotFound);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.catalog_sources")).Should().Be(0, "a failed set-up leaves the record as it was");
        (await broker.ListAsync()).Should().OnlyContain(entry => entry.Status == CatalogStatus.New);
    }

    [Fact]
    public async Task Switch_ShouldSetAnOffEntryUpOnlyWhenNothingWasEverSetUp()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var source = await PostSourceOfAsync(scope, registration.PipelineId);
        await host.ExecuteAsync("UPDATE scfd.post_sources SET catalog_key=@key WHERE id=@id", ("key", Anons), ("id", source));
        await CatalogSql.SetAsync(host.ConnectionString, Anons, false);
        await CatalogSql.SetAsync(host.ConnectionString, Caex, false);
        catalog.SetUp = _ => Result<CatalogSetUp>.Ok(new CatalogSetUp([]));
        var broker = scope.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>();

        EngineHost.Data(await broker.SwitchAsync(Anons, true, "subject-1")).Status.Should().Be(CatalogStatus.On);
        catalog.SetUps.Should().BeEmpty("an off entry that has sources resumes as it was");
        EngineHost.Data(await broker.SwitchAsync(Caex, true, "subject-1")).Status.Should().Be(CatalogStatus.On);
        catalog.SetUps.Should().Equal(new[] { Caex }, "an entry turned off while new has nothing to resume, so turning it on sets it up");
    }

    [Fact]
    public async Task Reconcile_ShouldStampExistingPostSourcesAndRecordThemOn_WithoutChangingARecord_AndBeIdempotent()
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
            await PostSourceOfAsync(scope, first.PipelineId), await PostSourceOfAsync(scope, second.PipelineId), await PostSourceOfAsync(scope, third.PipelineId),
        };
        catalog.Links = [new(Afisha, sources[0]), new(Anons, sources[1]), new(Caex, sources[2]), new(Caex, sources[2])];
        await CatalogSql.SetAsync(host.ConnectionString, Anons, false);

        await host.Services.ReconcileScfdPostSourceCatalogAsync(CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || '=' || coalesce(catalog_key,'-'), ',' ORDER BY key) FROM scfd.post_sources"))
            .Should().Be("anons_uz_source=test.anons,by_hand_example_source=-,caex_uz_source=test.caex,mstar_uz_source=test.afisha");
        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("test.afisha:true:existing,test.anons:false:test,test.caex:true:existing", "an existing record, the off one included, never changes");

        var recorded = await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources");

        await host.Services.ReconcileScfdPostSourceCatalogAsync(CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources")).Should().Be(recorded);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_sources WHERE catalog_key IS NOT NULL")).Should().Be(3);
        using var again = host.Services.CreateScope();
        var list = await again.ServiceProvider.GetRequiredService<PostSourceCatalogBroker>().ListAsync();

        list.Select(entry => (entry.Key, entry.Status)).Should().Equal((Afisha, CatalogStatus.On), (Anons, CatalogStatus.Off), (Caex, CatalogStatus.On));
        byHand.PipelineId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Reconcile_ShouldRecordAStampedKeyNoCatalogOffersAsOffUnregistered_KeepAnExistingRecord_AndBeIdempotent()
    {
        var catalog = Catalog();
        await using var host = await StartAsync(catalog);
        var gone = await host.RegisterAsync(host: "gone.example");
        var kept = await host.RegisterAsync(host: "kept.example");
        var offered = await host.RegisterAsync(host: "anons.uz");
        using var scope = host.Services.CreateScope();
        var sources = new[]
        {
            await PostSourceOfAsync(scope, gone.PipelineId), await PostSourceOfAsync(scope, kept.PipelineId), await PostSourceOfAsync(scope, offered.PipelineId),
        };
        await host.ExecuteAsync("UPDATE scfd.post_sources SET catalog_key='test.gone' WHERE id=@id", ("id", sources[0]));
        await host.ExecuteAsync("UPDATE scfd.post_sources SET catalog_key='test.kept' WHERE id=@id", ("id", sources[1]));
        await CatalogSql.SetAsync(host.ConnectionString, "test.kept", true);
        catalog.Links = [new(Anons, sources[2])];

        await host.Services.ReconcileScfdPostSourceCatalogAsync(CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || ':' || is_turned_on || ':' || updated_by, ',' ORDER BY key) FROM scfd.catalog_sources"))
            .Should().Be("test.anons:true:existing,test.gone:false:unregistered,test.kept:true:test",
                "a stamped key no catalog offers is off, an offered one is on, and an existing record never changes");
        (await host.ScalarAsync<bool>("SELECT NOT is_turned_on FROM scfd.catalog_sources WHERE key='test.gone'")).Should().BeTrue();

        var recorded = await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources");

        await host.Services.ReconcileScfdPostSourceCatalogAsync(CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT string_agg(key || updated_at::text, ',' ORDER BY key) FROM scfd.catalog_sources")).Should().Be(recorded);
    }

    private static TestCatalog Catalog() => new("test", TestCatalog.Entry(Afisha, "Afisha"), TestCatalog.Entry(Anons, "ANONS"), TestCatalog.Entry(Caex, "CAEx"));

    private static Task<EngineHost> StartAsync(IPostSourceCatalog catalog) => EngineHost.StartAsync(services =>
    {
        services.AddScfdPostSources();
        services.AddSingleton(catalog);
    });

    private static async Task<Guid> PostSourceOfAsync(IServiceScope scope, Guid pipelineId) =>
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId)).PostSourceId;
}
