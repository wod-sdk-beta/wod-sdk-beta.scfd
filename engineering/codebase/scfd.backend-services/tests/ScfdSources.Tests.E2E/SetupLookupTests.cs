using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdSources.Tests.E2E;

/// <summary>The setup verbs find the sources the host's sync accepted, and write none of them.</summary>
public sealed class SetupLookupTests
{
    private static readonly string[] SourceTables = ["content_publishers", "content_sources", "content_source_categories"];
    private static readonly string[] OperatorTables =
        ["tenants", "catalog_sources", "content_source_settings", "pipelines", "schedules", "subscriptions"];

    [Theory]
    [InlineData("marketplace")]
    [InlineData("ocharo")]
    public async Task Setup_ShouldFailNamingTheKeyAndChangeNoRow_WhenNoLoadedPackageDeclaresTheSource(string verb)
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = await SetupHost.StartAsync(database, []);
        var before = await StoreSnapshot.TakeAsync(host);

        var setup = await SetupHost.RunAsync(host, verb, RefusedArguments(verb));

        setup.Exit.Should().Be(1, setup.Error);
        setup.Output.Should().BeEmpty();
        setup.Error.Should().Contain($"{verb} setup refused: {Unavailable(FirstMissingKey(verb))}");
        (await StoreSnapshot.TakeAsync(host)).ChangedSince(before).Should().BeEmpty(
            "a refused setup writes no tenant, pipeline, subscription, key or catalog row");
    }

    [Theory]
    [InlineData("marketplace")]
    [InlineData("ocharo")]
    public async Task Setup_ShouldFailTheSame_WhenTheSourceIsStoredButThisHostLoadsNoPackageForIt(string verb)
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using (await SetupHost.StartAsync(database, Packages(verb)))
        {
        }

        await using var host = await SetupHost.StartAsync(database, []);
        string key = FirstMissingKey(verb);
        (await SyncGateHost.ScalarAsync<long>(host, "SELECT count(*) FROM scfd.content_sources WHERE key = @key", ("key", key)))
            .Should().Be(1, "another host stored the source");
        var before = await StoreSnapshot.TakeAsync(host);

        var setup = await SetupHost.RunAsync(host, verb, RefusedArguments(verb));

        setup.Exit.Should().Be(1, setup.Error);
        setup.Output.Should().BeEmpty();
        setup.Error.Should().Contain($"{verb} setup refused: {Unavailable(key)}");
        (await StoreSnapshot.TakeAsync(host)).ChangedSince(before).Should().BeEmpty(
            "a stored source this host did not accept is not available either");
    }

    [Theory]
    [InlineData("marketplace")]
    [InlineData("ocharo")]
    public async Task Setup_ShouldWriteNoPublisherSourceOrCategoryRow_WhenRunTwice(string verb)
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = await SetupHost.StartAsync(database, Packages(verb));

        var first = await SetupHost.RunAsync(host, verb, SetupArguments(verb));

        first.Exit.Should().Be(0, first.Error);
        var afterFirst = await StoreSnapshot.TakeAsync(host);
        afterFirst.Rows("content_publishers").Should().NotBeEmpty();
        afterFirst.Rows("content_sources").Should().NotBeEmpty();
        SetupHost.ClockOf(host).Advance(TimeSpan.FromDays(2));

        var second = await SetupHost.RunAsync(host, verb, SetupArguments(verb));

        second.Exit.Should().Be(0, second.Error);
        (await StoreSnapshot.TakeAsync(host)).ChangedSince(afterFirst).Should().NotContain(SourceTables);
    }

    [Theory]
    [InlineData("marketplace")]
    [InlineData("ocharo")]
    public async Task Setup_ShouldRewriteNoSettingPipelineOrSubscription_WhenItRunsAgainOverAnOperatorsChanges(string verb)
    {
        await using var host = await SetupHost.StartAsync(await ContentSourcePostgres.NewDatabaseAsync(), Packages(verb));
        string[] withSchedules = [.. SetupArguments(verb), "--schedules"];
        var first = await SetupHost.RunAsync(host, verb, withSchedules);
        first.Exit.Should().Be(0, first.Error);
        var asSetUp = await StoreSnapshot.TakeAsync(host);
        await ChangeAsAnOperatorAsync(host);
        var changed = await StoreSnapshot.TakeAsync(host);
        changed.ChangedSince(asSetUp).Should().Contain(["catalog_sources", "pipelines", "schedules", "subscriptions"]);
        SetupHost.ClockOf(host).Advance(TimeSpan.FromDays(2));

        var second = await SetupHost.RunAsync(host, verb, withSchedules);

        second.Exit.Should().Be(0, second.Error);
        (await StoreSnapshot.TakeAsync(host)).ChangedSince(changed).Should().NotContain(OperatorTables);
    }

    /// <summary>Changes one subscription's source, pipeline and status the way an operator does.</summary>
    private static async Task ChangeAsAnOperatorAsync(WebApplication host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        // Not every pipeline a setup subscribes to has a schedule to turn off.
        var scheduled = (await registry.GetAllPipelinesAsync()).ValueOrThrow().Where(item => item.Schedules.Any(row => row.IsEnabled)).ToDictionary(item => item.Id);
        var subscription = (await delivery.GetAllSubscriptionsAsync(null)).ValueOrThrow().First(item => item.PipelineId is { } id && scheduled.ContainsKey(id));
        var pipeline = scheduled[subscription.PipelineId!.Value];

        (await ContentSourceRunControls.SetAsync(host.Services, pipeline.ContentSourceId, isTurnedOn: false)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipeline.Id, new() { Name = "Renamed by the operator", Scope = pipeline.Scope, Schedules = [] }))
            .ValueOrThrow();
        (await delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow();
    }

    [Theory]
    [InlineData("marketplace")]
    [InlineData("ocharo")]
    public async Task Setup_ShouldNeverChangeTheStoredRowOfAPublisherOrSource_WhenNothingDeclaresIt(string verb)
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = await SetupHost.StartAsync(database, Packages(verb));
        await new HostSourceDeclarer(host.Services).DeclareSiteAsync("legacy.example");
        var before = await StoreSnapshot.TakeAsync(host);

        var setup = await SetupHost.RunAsync(host, verb, SetupArguments(verb));

        setup.Exit.Should().Be(0, setup.Error);
        (await StoreSnapshot.TakeAsync(host)).ChangedSince(before).Should().NotContain(SourceTables);
    }

    private static string Unavailable(string key)
    {
        return $"The content source '{key}' is not available: its package is not loaded on this host.";
    }

    /// <summary>Gets the packages a host loads so the verb's default setup finds every source it provisions.</summary>
    private static IEnumerable<ContentSourceSpec> Packages(string verb)
    {
        return verb == "marketplace" ? EverySource.MarketplaceSpecsOf(MarketplaceProfiles.Haven) : EverySource.OcharoDefaultSpecs;
    }

    private static string[] SetupArguments(string verb)
    {
        return verb == "marketplace" ? ["setup", "--profile", "haven"] : ["setup"];
    }

    private static string[] RefusedArguments(string verb)
    {
        return [
            .. SetupArguments(verb),
            "--schedules",
            .. verb == "marketplace" ? new[] { "--issue-key" } : ["--selector"]
        ];
    }

    /// <summary>Finds the key a setup names first on a host that loads no package but the deployed ones.</summary>
    private static string FirstMissingKey(string verb)
    {
        var keys = Packages(verb).Select(spec => spec.Key.Value).ToHashSet();
        IEnumerable<ContentSourceSpec?> inSetupOrder = verb == "marketplace"
            ? MarketplaceProfiles.Haven.Searches.Select(search => (ContentSourceSpec?)MarketplaceProvisioner.SpecOf(search.Site))
            : OcharoContentSourceRegistry.Current.Routes(includeInstagram: false).Select(route => OcharoContentSourceProvisioner.SpecOf(route));

        return inSetupOrder.OfType<ContentSourceSpec>().Select(spec => spec.Key.Value).First(keys.Contains);
    }
}
