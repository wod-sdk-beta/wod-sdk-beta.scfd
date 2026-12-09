using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoFashionFilter = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Catalog;

/// <summary>The catalogs the image ships to an instance: the Ocharo registry's collectible publishers and the marketplace sites,
/// and how setup treats an entry the instance turned off.</summary>
public sealed class PostSourceCatalogTests
{
    [Fact]
    public void OcharoCatalog_ShouldListTheCollectiblePublishersOnly_UnderOcharoKeys()
    {
        var registry = OcharoPostSourceRegistry.Current;
        var collectible = registry.PostPublishers.Where(publisher => publisher.Channels.Any(channel => channel.Mode is "reader" or "provider")).ToArray();

        var entries = Ocharo().Entries();

        entries.Should().HaveCount(67).And.OnlyContain(entry => entry.Key.StartsWith("ocharo.", StringComparison.Ordinal)
            && entry.Catalog == "ocharo" && entry.Type == CatalogType.Events && entry.Channels >= 1 && entry.Hosts.Count >= 1);
        entries.Select(entry => entry.Key).Should().Equal(collectible.OrderBy(publisher => publisher.Rank).Select(publisher => "ocharo." + publisher.Id));
        var planned = registry.PostPublishers.Except(collectible).Select(publisher => "ocharo." + publisher.Id);
        planned.Should().NotBeEmpty("the registry holds publishers nothing of which could run").And.NotIntersectWith(entries.Select(entry => entry.Key));
        var afisha = entries.Single(entry => entry.Key == "ocharo.afisha");
        afisha.Name.Should().Be("Afisha Uzbekistan");
        afisha.Channels.Should().Be(3);
        afisha.Hosts.Should().BeEquivalentTo(new[]
        {
            new CatalogHost(PostSourceType.Web, new Uri("https://www.afisha.uz/")), new CatalogHost(PostSourceType.Instagram, new Uri("https://www.instagram.com/afishauzb/")),
        });
        entries.Where(entry => entry.Hosts.Any(host => host.Type == PostSourceType.Instagram)).Should().NotBeEmpty("an Instagram publisher is an entry too");
    }

    [Fact]
    public void MarketplaceCatalog_ShouldListEachDistinctSiteOnce_UnderMarketplaceKeys()
    {
        var entries = Marketplace().Entries();

        entries.Select(entry => entry.Key).Should().Equal("marketplace.olx_uz", "marketplace.joymee_uz", "marketplace.birbir_uz", "marketplace.domtut_uz",
            "marketplace.hata_uz", "marketplace.realting_uz", "marketplace.realt24_uz", "marketplace.salomuy_uz", "marketplace.etagi_tashkent", "marketplace.immo_uz");
        entries.Should().OnlyContain(entry => entry.Catalog == "marketplace" && entry.Type == CatalogType.Listings);
        entries.Select(entry => entry.Channels).Should().Equal(10, 2, 2, 1, 1, 2, 2, 1, 2, 2);
        entries.Single(entry => entry.Key == "marketplace.olx_uz").Hosts.Should().Equal([new CatalogHost(PostSourceType.Web, new Uri("https://www.olx.uz/"))]);
        entries.Single(entry => entry.Key == "marketplace.birbir_uz").Hosts.Should().BeEquivalentTo(
        [
            new CatalogHost(PostSourceType.Web, new Uri($"https://{BirBirSourceAdapter.Host}/import")), new CatalogHost(PostSourceType.Web, new Uri($"https://{BirBirSourceAdapter.Host}/")),
        ], "BirBir's import and collection variants are two sources of one entry, at two addresses");
    }

    [Fact]
    public async Task OcharoSetup_ShouldTurnOnEveryEntryItSetsUp_SkipAnOffEntryWhenItNamesNoPublisher_AndTurnItOnWhenItNamesIt()
    {
        var records = new FakeRecords { Off = { "ocharo.afisha" } };
        var provisioner = Provisioner(records);

        var bulk = Value(await provisioner.EnsureAsync());

        bulk.Skipped.Should().Equal("ocharo.afisha");
        bulk.PostSources.Should().NotContain(row => row.PostPublisherId == "afisha").And.Contain(row => row.PostPublisherId == "anons");
        records.SetUps.Select(call => call.Key).Should().Contain("ocharo.anons").And.NotContain("ocharo.afisha");
        records.SetUps.Should().OnlyContain(call => !call.IsOverrideOff && call.PostSources.Count >= 1);
        records.SetUps.Select(call => call.Key).Should().OnlyHaveUniqueItems();

        records.SetUps.Clear();
        var named = Value(await provisioner.EnsureAsync(postPublisherIds: ["afisha"]));

        named.Skipped.Should().BeEmpty();
        named.PostSources.Should().OnlyContain(row => row.PostPublisherId == "afisha");
        var call = records.SetUps.Should().ContainSingle().Subject;
        (call.Key, call.IsOverrideOff, call.PostSources.Count).Should().Be(("ocharo.afisha", true, 1), "naming the publisher turns it on even when it was off; its two channels share one source");
    }

    [Fact]
    public async Task OcharoSetup_ShouldLeaveTheStampingToItsCaller_WhenAskedNotToRecord()
    {
        var records = new FakeRecords { Off = { "ocharo.afisha" } };

        var setup = Value(await Provisioner(records).EnsureAsync(postPublisherIds: ["afisha"], recordCatalog: false));

        records.SetUps.Should().BeEmpty("the catalog's own set-up stamps and records after every step succeeded");
        setup.PostSources.Should().NotBeEmpty();
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldSkipAnOffSiteForAProfile_AndSetUpOnlyTheNamedSiteForAnEntry()
    {
        var records = new FakeRecords { Off = { "marketplace.olx_uz" } };
        var provisioner = MarketplaceProvisioner(records);

        var bulk = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        bulk.Skipped.Should().Equal("marketplace.olx_uz");
        bulk.Searches.Select(search => search.Key).Should().Equal("joymee-apartments-rent", "birbir-apartments-rent", "birbir-collection", "domtut-apartments-rent");
        records.SetUps.Select(call => call.Key).Should().BeEquivalentTo(["marketplace.joymee_uz", "marketplace.birbir_uz", "marketplace.domtut_uz"]);
        records.SetUps.Single(call => call.Key == "marketplace.birbir_uz").PostSources.Should().HaveCount(2);
        records.SetUps.Should().OnlyContain(call => !call.IsOverrideOff);

        records.SetUps.Clear();
        var site = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven, siteKey: "olx_uz"));

        site.Skipped.Should().BeEmpty();
        site.Searches.Select(search => search.Key).Should().Equal("apartments-rent", "houses-rent", "daily-rent");
        var call = records.SetUps.Should().ContainSingle().Subject;
        (call.Key, call.IsOverrideOff, call.PostSources.Count).Should().Be(("marketplace.olx_uz", true, 1));
    }

    [Fact]
    public async Task Setup_ShouldSkipNothingAndStampNothing_WithoutTheInstancesCatalogRecords()
    {
        var registry = new FakeRegistrationBroker();
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]);

        var setup = Value(await new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), delivery).EnsureAsync());

        setup.Skipped.Should().BeEmpty();
        setup.PostSources.Should().HaveCount(61);
    }

    private static OcharoPostSourceCatalog Ocharo() => new(new FakeRegistrationBroker(), Provisioner(new FakeRecords()));

    private static MarketplacePostSourceCatalog Marketplace() => new(new FakeRegistrationBroker(), MarketplaceProvisioner(new FakeRecords()));

    private static OcharoPostSourceProvisioner Provisioner(FakeRecords records)
    {
        var registry = new FakeRegistrationBroker();
        return new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]), records);
    }

    private static MarketplaceProvisioner MarketplaceProvisioner(FakeRecords records)
    {
        var registry = new FakeRegistrationBroker();
        return new MarketplaceProvisioner(registry, new FakePostSourceDeclarations(registry), new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new MarketplaceListingFilter()]), records);
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private sealed class FakeRecords : IPostSourceCatalogRecords
    {
        internal HashSet<string> Off { get; } = [];

        internal List<(string Key, IReadOnlyCollection<Guid> PostSources, bool IsOverrideOff)> SetUps { get; } = [];

        public Task<IReadOnlySet<string>> OffKeysAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlySet<string>>(Off);

        public Task RecordSetUpAsync(string entryKey, IReadOnlyCollection<Guid> postSourceIds, bool overrideOff, CancellationToken cancellationToken = default)
        {
            SetUps.Add((entryKey, postSourceIds, overrideOff));
            return Task.CompletedTask;
        }
    }
}
