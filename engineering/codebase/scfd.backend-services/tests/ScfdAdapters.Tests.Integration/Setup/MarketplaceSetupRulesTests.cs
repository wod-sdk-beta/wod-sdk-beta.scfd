using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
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
        var first = (await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven))).ValueOrThrow();
        var before = await SchemaSnapshot.TakeAsync(host.ConnectionString, Declared);
        before["content_sources"].Should().NotStartWith("0:", "the sync stored sources, so the comparison reads rows");
        before["content_source_categories"].Should().NotStartWith("0:", "the OLX package binds a category enum, so the comparison reads category rows");

        host.Clock.Advance(TimeSpan.FromHours(6));
        var second = (await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven))).ValueOrThrow();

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

            (await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven))).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromHours(6));
            (await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven, siteKey: "olx_uz"))).ValueOrThrow();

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

    private static void Loaded(IServiceCollection services)
    {
        Provisioned(services);
        SetupHost.AddUnrelatedPackage(services);
    }

    private static void Provisioned(IServiceCollection services)
    {
        services.AddScfdListingContentSources();
    }

    private static void NotLoaded(IServiceCollection services)
    {
        services.AddScfdListingContentSources();
        services.RemoveAll<ContentPackageDeclaration>();
        services.RemoveAll<PipelinePlanDeclaration>();
        services.RemoveAll<SourceReaderBinding>();
        SetupHost.AddUnrelatedPackage(services);
    }

    private static void AssertNotAvailable(Result<MarketplaceSetup> result)
    {
        var failure = result.Should().BeOfType<Result<MarketplaceSetup>.Failure>().Subject;

        failure.Error.Type.Should().Be(AppErrorType.Conflict);
        failure.Error.Message.Should().Contain($"'{Key}'").And.Contain("not loaded");
    }
}
