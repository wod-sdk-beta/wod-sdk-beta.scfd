using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>The rules of marketplace setup over a real store: a lookup over synced sources, no declaration.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class MarketplaceSetupRulesTests
{
    private const string Key = "olx_uz_website";
    private static readonly string[] Declared = ["content_publishers", "content_sources", "content_source_categories"];

    [Fact]
    public async Task Setup_ShouldFailNamingTheKeyAndChangeNoRow_WhenThePackageIsNotLoaded()
    {
        await using var host = await SetupHost.StartAsync(SetupHost.NewClock(), NotLoaded);
        (await host.ScalarAsync<long>($"SELECT count(*) FROM scfd.content_sources WHERE key = '{Key}'")).Should().Be(0, "no sync stored the source");
        var before = await SchemaSnapshot.TakeAsync(host.ConnectionString);

        var result = await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(
            setup => setup.EnsureAsync(MarketplaceProfiles.Haven, keys: MarketplaceKeyActionType.Issue));

        AssertNotAvailable(result);
        (await SchemaSnapshot.TakeAsync(host.ConnectionString)).Should().Equal(before, "no table changed: tenant, pipeline, subscription, key and catalog included");
    }

    [Fact]
    public async Task Setup_ShouldFailNamingTheKeyAndChangeNoRow_WhenTheSourceIsStoredButThisHostDidNotLoadItsPackage()
    {
        await using var connectionString = await SetupHost.NewDatabaseAsync();
        var clock = SetupHost.NewClock();
        await using (await SetupHost.StartAsync(connectionString, clock, Loaded))
        {
        }

        await using var host = await SetupHost.StartAsync(connectionString, clock, NotLoaded);
        (await host.ScalarAsync<long>($"SELECT count(*) FROM scfd.content_sources WHERE key = '{Key}'")).Should().Be(1, "an earlier boot stored the source");
        var before = await SchemaSnapshot.TakeAsync(host.ConnectionString);

        var result = await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(
            setup => setup.EnsureAsync(MarketplaceProfiles.Haven, keys: MarketplaceKeyActionType.Issue));

        AssertNotAvailable(result);
        (await SchemaSnapshot.TakeAsync(host.ConnectionString)).Should().Equal(before, "no table changed: tenant, pipeline, subscription, key and catalog included");
    }

    [Fact]
    public async Task Setup_ShouldWriteNoPublisherSourceOrCategoryRow_WhenItRunsTwiceWithTheClockMovedOn()
    {
        await using var host = await SetupHost.StartAsync(SetupHost.NewClock(), Loaded);
        var first = Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven)));
        var before = await SchemaSnapshot.TakeAsync(host.ConnectionString, Declared);
        before["content_sources"].Should().NotStartWith("0:", "the sync stored sources, so the comparison reads rows");
        before["content_source_categories"].Should().NotStartWith("0:", "the OLX package binds a category enum, so the comparison reads category rows");

        host.Clock.Advance(TimeSpan.FromHours(6));
        var second = Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven)));

        second.Should().BeEquivalentTo(first, "the second setup finds what the first made");
        (await SchemaSnapshot.TakeAsync(host.ConnectionString, Declared)).Should().Equal(before, "no row of the three tables was written, whatever its columns say");
    }

    [Fact]
    public async Task Setup_ShouldWriteNoPublisherOrSourceRow_AndLeaveAnAbsentPackagesSourcesIneligible_UntilItReturns()
    {
        await using var connectionString = await SetupHost.NewDatabaseAsync();
        var clock = SetupHost.NewClock();
        var files = new InMemoryFiles(new FakeFilesOptions(), clock);
        Guid[] absent;
        string stored;
        await using (var full = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, Loaded)))
        {
            absent = await full.UnrelatedSourceIdsAsync();
            stored = await full.UnrelatedRowsAsync();
            full.EligibleSourceIds.Should().Contain(absent);
        }

        clock.Advance(TimeSpan.FromHours(6));
        await using (var host = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, Provisioned)))
        {
            var rows = await SchemaSnapshot.TakeAsync(host.ConnectionString, "content_publishers", "content_sources");

            Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven)));
            host.Clock.Advance(TimeSpan.FromHours(6));
            Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven, allowAi: true, siteKey: "olx_uz")));

            (await SchemaSnapshot.TakeAsync(host.ConnectionString, "content_publishers", "content_sources"))
                .Should().Equal(rows, "setup writes neither the row it provisions nor another stored one");
            (await host.UnrelatedRowsAsync()).Should().Be(stored);
            host.EligibleSourceIds.Should().NotBeEmpty().And.NotContain(absent);
        }

        clock.Advance(TimeSpan.FromHours(6));
        await using var returned = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, Loaded));
        returned.EligibleSourceIds.Should().Contain(absent);
        (await returned.UnrelatedRowsAsync()).Should().Be(stored);
    }

    [Fact]
    public async Task Setup_ShouldChangeOnlyTheModelProcessingModeAndUpdatedAtOfThatSourcesSettings_WhenAModeIsGiven()
    {
        await using var host = await SetupHost.StartAsync(SetupHost.NewClock(), Loaded);
        Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven)));
        var settings = await host.SettingsOfAsync(Key);
        var rest = await RestOfSettingsAsync(host);
        var rows = await SchemaSnapshot.TakeAsync(host.ConnectionString, "content_publishers", "content_sources");
        host.Clock.Advance(TimeSpan.FromHours(6));

        var result = Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(
            setup => setup.EnsureAsync(MarketplaceProfiles.Haven, modelProcessing: ModelProcessingModeType.Manual)));

        var changed = await host.SettingsOfAsync(Key);
        SchemaSnapshot.ChangedColumns(settings, changed).Should().Equal("model_processing_mode_type", "updated_at");
        changed["model_processing_mode_type"]!.GetValue<string>().Should().NotBe(settings["model_processing_mode_type"]!.GetValue<string>());
        DateTimeOffset.Parse(changed["updated_at"]!.GetValue<string>()).Should().Be(host.Clock.GetUtcNow(), "the change is stamped with the moved-on clock");
        (await RestOfSettingsAsync(host)).Should().Be(rest, "no other source's settings row was written");
        (await SchemaSnapshot.TakeAsync(host.ConnectionString, "content_publishers", "content_sources")).Should().Equal(rows, "the source and publisher rows stay as they were");
        Value(await host.RunAsync<IRegistrationBroker, Result<ContentSourceModel>>(registry => registry.GetContentSourceAsync(result.Searches[0].ContentSourceId)))
            .ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);

        host.Clock.Advance(TimeSpan.FromHours(6));
        Value(await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(
            setup => setup.EnsureAsync(MarketplaceProfiles.Haven, modelProcessing: ModelProcessingModeType.Manual)));

        SchemaSnapshot.ChangedColumns(changed, await host.SettingsOfAsync(Key)).Should().BeEmpty("a mode the source already has is not written again");
    }

    [Fact]
    public async Task Setup_ShouldSetUpImportOnlySites_WhenTheInstanceOpensItsSourcesToModels()
    {
        await using var host = await SetupHost.StartAsync(SetupHost.NewClock(), services =>
        {
            services.AddScfdListingContentSources().UseEveryMarketplaceSite();
            services.Configure<ScfdContentSourceOptions>(options => options.DefaultModelProcessingMode = ModelProcessingModeType.Auto);
        });

        var result = await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven));

        Value(result).Searches.Should().Contain(search => search.IsImportOnly);
        (await host.ScalarAsync<string>("""
            SELECT string_agg(DISTINCT (s.url LIKE '%/import')::text || ':' || t.model_processing_mode_type, ',')
            FROM scfd.content_source_settings t JOIN scfd.content_sources s ON s.id = t.content_source_id
            """)).Should().Be("false:auto,true:off", "only an import source takes no model, whatever the instance's default");
    }

    private static void Loaded(IServiceCollection services)
    {
        Provisioned(services);
        SetupHost.AddUnrelatedPackage(services);
    }

    private static void Provisioned(IServiceCollection services) => services.AddScfdListingContentSources();

    private static void NotLoaded(IServiceCollection services)
    {
        services.AddScfdListingContentSources();
        services.RemoveAll<ContentPackageDeclaration>();
        services.RemoveAll<PipelinePlanDeclaration>();
        services.RemoveAll<SourceReaderBinding>();
        SetupHost.AddUnrelatedPackage(services);
    }

    private static Task<string> RestOfSettingsAsync(SetupHost host) => host.ScalarAsync<string>($"""
        SELECT coalesce(md5(string_agg(t.xmin::text || t::text, E'\n' ORDER BY t::text)), '-') FROM scfd.content_source_settings t
        JOIN scfd.content_sources s ON s.id = t.content_source_id WHERE s.key <> '{Key}'
        """);

    private static void AssertNotAvailable(Result<MarketplaceSetup> result)
    {
        var failure = result.Should().BeOfType<Result<MarketplaceSetup>.Failure>().Subject;

        failure.Error.Type.Should().Be(AppErrorType.Conflict);
        failure.Error.Message.Should().Contain($"'{Key}'").And.Contain("not loaded");
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
