using AwesomeAssertions;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Catalog;

/// <summary>The catalogs the image ships to an instance, and how setup treats an entry turned off.</summary>
public sealed class ContentSourceCatalogTests
{
    [Fact]
    public void OcharoCatalog_ShouldOfferExactlyAfisha_AsItsWebChannelsOnly()
    {
        var registry = OcharoContentSourceRegistry.Current;

        var entries = Ocharo().Entries();

        entries.Select(entry => entry.Key).Should().Equal("ocharo.afisha");
        entries.Should().OnlyContain(entry => entry.Catalog == "ocharo" && entry.Type == CatalogType.Events);
        var afisha = entries.Single();
        afisha.Name.Should().Be("Afisha Uzbekistan");
        afisha.Channels.Should().Be(2, "Afisha's fashion and exhibition pages are its web channels; its Instagram channel is not registered");
        afisha.Hosts.Should().Equal([new CatalogHost(PlatformInstanceType.Other, new Uri("https://www.afisha.uz/"))]);
        registry.ContentPublishers.Count(publisher => publisher.Channels.Any(channel => channel.Mode is "reader" or "provider")).Should().BeGreaterThan(1,
            "the registry still declares the publishers that are not registered");
        registry.Routes(includeInstagram: true, registry.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .Should().Contain(route => route.ContentPublisher.Id == "anons").And.Contain(route => route.Profile.PlatformInstanceType == PlatformInstanceType.Instagram,
                "the registry keeps returning every route, so its data checks cover them all");
    }

    [Fact]
    public void MarketplaceCatalog_ShouldOfferExactlyOlx_UnderItsMarketplaceKey()
    {
        var entries = Marketplace().Entries();

        entries.Select(entry => entry.Key).Should().Equal("marketplace.olx_uz");
        entries.Should().OnlyContain(entry => entry.Catalog == "marketplace" && entry.Type == CatalogType.Listings);
        entries.Single().Channels.Should().Be(10);
        entries.Single().Hosts.Should().Equal([new CatalogHost(PlatformInstanceType.Other, new Uri("https://www.olx.uz/"))]);
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).Distinct().Should().HaveCountGreaterThan(1,
            "the profiles still declare the sites that are not registered");
    }

    [Fact]
    public async Task OcharoSetup_ShouldSkipAnOffEntryWhenItNamesNoPublisher_AndTurnItOnWhenItNamesIt()
    {
        var records = new FakeRecords { Off = { "ocharo.afisha" } };
        var provisioner = await ProvisionerAsync(records);

        var bulk = Value(await provisioner.EnsureAsync());

        bulk.Skipped.Should().Equal("ocharo.afisha");
        bulk.ContentSources.Should().BeEmpty("Afisha is the one registered publisher and the instance turned it off");
        records.SetUps.Should().BeEmpty();

        var named = Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"]));

        named.Skipped.Should().BeEmpty();
        named.ContentSources.Should().OnlyContain(row => row.ContentPublisherId == "afisha");
        var call = records.SetUps.Should().ContainSingle().Subject;
        (call.Key, call.IsOverrideOff, call.ContentSources.Count).Should().Be(("ocharo.afisha", true, 1), "naming the publisher turns it on even when it was off; its two web channels share one source");
    }

    [Fact]
    public async Task OcharoSetup_ShouldTurnOnTheRegisteredEntryOnly_AndRefuseAPublisherThatIsNotRegistered()
    {
        var records = new FakeRecords();
        var provisioner = await ProvisionerAsync(records);

        var bulk = Value(await provisioner.EnsureAsync(includeInstagram: true));

        bulk.Skipped.Should().BeEmpty();
        bulk.ContentSources.Should().NotBeEmpty().And.OnlyContain(row => row.ContentPublisherId == "afisha" && row.ContentSourceKey == "afisha-uz");
        records.SetUps.Select(call => call.Key).Should().Equal("ocharo.afisha");
        records.SetUps.Should().OnlyContain(call => !call.IsOverrideOff && call.ContentSources.Count == 1);

        var refused = await provisioner.EnsureAsync(contentPublisherIds: ["anons"]);

        refused.Should().BeOfType<Result<OcharoSetup>.Failure>().Which.Error.Message.Should().Contain("No selected collector for anons");
        (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], includeInstagram: true)).Should().BeOfType<Result<OcharoSetup>.Success>()
            .Which.Value.ContentSources.Should().OnlyContain(row => row.ContentSourceKey == "afisha-uz", "Afisha's Instagram channel is not registered");
    }

    [Fact]
    public async Task OcharoSetup_ShouldLeaveTheStampingToItsCaller_WhenAskedNotToRecord()
    {
        var records = new FakeRecords { Off = { "ocharo.afisha" } };

        var setup = Value(await (await ProvisionerAsync(records)).EnsureAsync(contentPublisherIds: ["afisha"], recordCatalog: false));

        records.SetUps.Should().BeEmpty("the catalog's own set-up stamps and records after every step succeeded");
        setup.ContentSources.Should().NotBeEmpty();
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldSkipAnOffSiteForAProfile_AndSetUpOnlyTheNamedSiteForAnEntry()
    {
        var records = new FakeRecords { Off = { "marketplace.olx_uz" } };
        var provisioner = await MarketplaceProvisionerAsync(records);

        var bulk = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        bulk.Skipped.Should().Equal("marketplace.olx_uz");
        bulk.Searches.Should().BeEmpty("OLX is the one registered site and the instance turned it off");
        records.SetUps.Should().BeEmpty();

        var site = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven, siteKey: "olx_uz"));

        site.Skipped.Should().BeEmpty();
        site.Searches.Select(search => search.Key).Should().Equal("apartments-rent", "houses-rent", "daily-rent");
        var call = records.SetUps.Should().ContainSingle().Subject;
        (call.Key, call.IsOverrideOff, call.ContentSources.Count).Should().Be(("marketplace.olx_uz", true, 1));
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldSetUpTheRegisteredSiteOnly_AndRefuseASiteThatIsNotRegistered()
    {
        var records = new FakeRecords();
        var provisioner = await MarketplaceProvisionerAsync(records);

        var bulk = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        bulk.Searches.Select(search => search.Key).Should().Equal("apartments-rent", "houses-rent", "daily-rent");
        records.SetUps.Select(call => call.Key).Should().Equal("marketplace.olx_uz");

        var refused = await provisioner.EnsureAsync(MarketplaceProfiles.Haven, siteKey: "joymee_uz");

        refused.Should().BeOfType<Result<MarketplaceSetup>.Failure>().Which.Error.Message.Should().Contain("no registered searches on the site joymee_uz");
    }

    [Fact]
    public async Task Setup_ShouldSkipNothingAndStampNothing_WithoutTheInstancesCatalogRecords()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);

        var setup = Value(await (await SyncedSources.OcharoAsync(registry, delivery)).EnsureAsync());

        setup.Skipped.Should().BeEmpty();
        setup.ContentSources.Should().HaveCount(2).And.OnlyContain(row => row.ContentPublisherId == "afisha");
    }

    private static OcharoContentSourceCatalog Ocharo()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        return new(registry, new SyncedSources(registry).Ocharo(Delivery(registry), new FakeRecords()));
    }

    private static MarketplaceContentSourceCatalog Marketplace()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        return new(registry, new SyncedSources(registry).Marketplace(MarketplaceDelivery(registry), new FakeRecords()));
    }

    private static Task<OcharoContentSourceProvisioner> ProvisionerAsync(FakeRecords records)
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        return SyncedSources.OcharoAsync(registry, Delivery(registry), records);
    }

    private static Task<MarketplaceProvisioner> MarketplaceProvisionerAsync(FakeRecords records)
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        return SyncedSources.MarketplaceAsync(registry, MarketplaceDelivery(registry), records);
    }

    private static FakeDeliveryBroker Delivery(FakeRegistrationBroker registry) =>
        new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);

    private static FakeDeliveryBroker MarketplaceDelivery(FakeRegistrationBroker registry) =>
        new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new MarketplaceListingFilter()]);

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private sealed class FakeRecords : IContentSourceCatalogRecords
    {
        internal HashSet<string> Off { get; } = [];

        internal List<(string Key, IReadOnlyCollection<Guid> ContentSources, bool IsOverrideOff)> SetUps { get; } = [];

        public Task<IReadOnlySet<string>> OffKeysAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlySet<string>>(Off);

        public Task RecordSetUpAsync(string entryKey, IReadOnlyCollection<Guid> contentSourceIds, bool overrideOff, CancellationToken cancellationToken = default)
        {
            SetUps.Add((entryKey, contentSourceIds, overrideOff));
            return Task.CompletedTask;
        }
    }
}
