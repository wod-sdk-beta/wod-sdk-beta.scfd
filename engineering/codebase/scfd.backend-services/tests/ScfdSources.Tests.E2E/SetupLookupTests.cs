using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdSources.Tests.E2E;

/// <summary>The setup verbs find the sources the host's sync accepted, and write none of them.</summary>
public sealed class SetupLookupTests
{
    private static readonly string[] SourceTables = ["content_publishers", "content_sources", "content_source_categories"];

    [Theory]
    [InlineData("marketplace")]
    [InlineData("ocharo")]
    public async Task Setup_fails_naming_the_key_and_changes_no_row_when_no_loaded_package_declares_the_source(string verb)
    {
        await using var host = await SetupHost.StartAsync(await ContentSourcePostgres.NewDatabaseAsync(), []);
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
    public async Task Setup_fails_the_same_when_the_source_is_stored_but_this_host_loads_no_package_for_it(string verb)
    {
        string database = await ContentSourcePostgres.NewDatabaseAsync();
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
    public async Task Setup_twice_writes_no_publisher_source_or_category_row(string verb)
    {
        await using var host = await SetupHost.StartAsync(await ContentSourcePostgres.NewDatabaseAsync(), Packages(verb));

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
    public async Task Setup_never_changes_is_registered_of_a_stored_publisher_or_source(string verb)
    {
        await using var host = await SetupHost.StartAsync(await ContentSourcePostgres.NewDatabaseAsync(), Packages(verb));
        var legacy = await new HostSourceDeclarer(host.Services).DeclareSiteAsync("legacy.example");
        await SyncGateHost.ScalarAsync<object?>(host, "UPDATE scfd.content_publishers SET is_registered = false "
            + "WHERE id = (SELECT content_publisher_id FROM scfd.content_sources WHERE id = @id)", ("id", legacy.Id));
        await SyncGateHost.ScalarAsync<object?>(host, "UPDATE scfd.content_sources SET is_registered = false WHERE id = @id", ("id", legacy.Id));
        var before = await StoreSnapshot.TakeAsync(host);

        var setup = await SetupHost.RunAsync(host, verb, SetupArguments(verb));

        setup.Exit.Should().Be(0, setup.Error);
        var after = await StoreSnapshot.TakeAsync(host);
        foreach (string table in new[] { "content_publishers", "content_sources" })
        {
            Registered(before, table).Should().ContainValue(false, "a stored source nothing declares stays unregistered")
                .And.ContainValue(true);
            Registered(after, table).Should().BeEquivalentTo(Registered(before, table), table);
        }
    }

    [Fact]
    public async Task Ocharo_setup_with_a_model_processing_mode_updates_only_that_mode_and_time_of_the_sources_settings()
    {
        await using var host = await SetupHost.StartAsync(await ContentSourcePostgres.NewDatabaseAsync(), EverySource.OcharoSpecsOf("anons"));
        await using var scope = host.Services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<OcharoContentSourceProvisioner>();
        Assert.IsType<Result<OcharoSetup>.Success>(await provisioner.EnsureAsync(contentPublisherIds: ["anons"], recordCatalog: false));
        var before = await StoreSnapshot.TakeAsync(host);
        SetupHost.ClockOf(host).Advance(TimeSpan.FromDays(1));

        var setup = await provisioner.EnsureAsync(contentPublisherIds: ["anons"], modelProcessing: ModelProcessingModeType.Auto, recordCatalog: false);

        Assert.IsType<Result<OcharoSetup>.Success>(setup);
        AssertOnlyTheModeChanged(before, await StoreSnapshot.TakeAsync(host), EverySource.OcharoSpecsOf("anons").Single().Key.Value);
    }

    [Fact]
    public async Task Marketplace_setup_with_a_model_processing_mode_updates_only_that_mode_and_time_of_the_sources_settings()
    {
        await using var host = await SetupHost.StartAsync(await ContentSourcePostgres.NewDatabaseAsync(), Packages("marketplace"));
        await using var scope = host.Services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<MarketplaceProvisioner>();
        var site = MarketplaceSite.Joymee;
        Assert.IsType<Result<MarketplaceSetup>.Success>(
            await provisioner.EnsureAsync(MarketplaceProfiles.Haven, siteKey: site.Key, recordCatalog: false));
        var before = await StoreSnapshot.TakeAsync(host);
        SetupHost.ClockOf(host).Advance(TimeSpan.FromDays(1));

        var setup = await provisioner.EnsureAsync(MarketplaceProfiles.Haven, modelProcessing: ModelProcessingModeType.Auto,
            siteKey: site.Key, recordCatalog: false);

        Assert.IsType<Result<MarketplaceSetup>.Success>(setup);
        AssertOnlyTheModeChanged(before, await StoreSnapshot.TakeAsync(host), MarketplaceProvisioner.SpecOf(site).Key.Value);
    }

    /// <summary>Checks that one source's settings row changed its mode and time, and nothing else in the store did.</summary>
    private static void AssertOnlyTheModeChanged(StoreSnapshot before, StoreSnapshot after, string sourceKey)
    {
        after.ChangedSince(before).Should().Equal(["content_source_settings"], "the source and its publisher keep their rows");
        string id = after.Rows("content_sources").Single(row => row.Text("key") == sourceKey).Text("id");
        var earlier = before.Rows("content_source_settings").ToDictionary(row => row.Text("content_source_id"));
        var changed = after.Rows("content_source_settings").Where(row => row.Signature != earlier[row.Text("content_source_id")].Signature).ToArray();

        after.Rows("content_source_settings").Should().HaveSameCount(earlier);
        changed.Should().ContainSingle().Which.Text("content_source_id").Should().Be(id);
        changed[0].ChangedColumns(earlier[id]).Should().BeEquivalentTo(["model_processing_mode_type", "updated_at"]);
    }

    /// <summary>Reads each row's key and whether it is registered, for a table that has both.</summary>
    private static Dictionary<string, bool> Registered(StoreSnapshot snapshot, string table) =>
        snapshot.Rows(table).ToDictionary(row => row.Text("key"), row => row.Flag("is_registered"));

    private static string Unavailable(string key) => $"The content source '{key}' is not available: its package is not loaded on this host.";

    /// <summary>Gets the packages a host loads so the verb's default setup finds every source it provisions.</summary>
    private static IEnumerable<ContentSourceSpec> Packages(string verb) =>
        verb == "marketplace" ? EverySource.MarketplaceSpecsOf(MarketplaceProfiles.Haven) : EverySource.OcharoDefaultSpecs;

    private static string[] SetupArguments(string verb) => verb == "marketplace" ? ["setup", "--profile", "haven"] : ["setup"];

    private static string[] RefusedArguments(string verb) =>
        [.. SetupArguments(verb), "--schedules", .. verb == "marketplace" ? new[] { "--issue-key" } : ["--selector"]];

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
