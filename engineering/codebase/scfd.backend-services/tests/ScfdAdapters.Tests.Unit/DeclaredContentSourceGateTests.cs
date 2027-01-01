using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit;

/// <summary>The specs setup looks its sources up by, and its refusal of a source this host did not accept.</summary>
public sealed class DeclaredContentSourceGateTests
{
    [Fact]
    public void SpecValid_ShouldPassEverySpec_WhenOcharoRegistryIncludesInstagram()
    {
        var specs = OcharoSpecs(includeInstagram: true, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id));

        specs.Select(spec => spec.PlatformInstanceType).Distinct()
            .Should().Contain([PlatformInstanceType.Other, PlatformInstanceType.Telegram, PlatformInstanceType.Instagram]);
        PassTheChecks(specs);
    }

    [Fact]
    public void SpecOf_ShouldKeyFestAndStoreUnderTeploAndPassChecks_WhenInstagramIsIncluded()
    {
        var specs = OcharoSpecs(includeInstagram: true, ["teplo"]);

        foreach (string handle in new[] { "teplofest", "teplostore_2022" })
        {
            var spec = specs.Should().ContainSingle(item => item.Url.AbsolutePath.Trim('/') == handle).Subject;

            spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Instagram);
            spec.ContentPublisherKey.Value.Should().Be("teplo");
        }

        PassTheChecks(specs);
    }

    [Fact]
    public void SpecOf_ShouldYieldInstagramSpecs_WhenInstagramIsIncluded()
    {
        var withoutInstagram = OcharoSpecs(includeInstagram: false, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id));
        var withInstagram = OcharoSpecs(includeInstagram: true, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id));

        withoutInstagram.Should().NotBeEmpty().And.NotContain(spec => spec.PlatformInstanceType == PlatformInstanceType.Instagram);
        withInstagram.Where(spec => spec.PlatformInstanceType == PlatformInstanceType.Instagram).Select(spec => spec.Url.AbsolutePath.Trim('/'))
            .Should().Contain(["teplofest", "teplostore_2022"]);
    }

    [Fact]
    public void SpecValid_ShouldPassEverySpec_WhenSpecsComeFromMarketplaceProfiles()
    {
        MarketplaceProfiles.All.Should().NotBeEmpty();

        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            var specs = profile.Searches.Select(search => MarketplaceProvisioner.SpecOf(search.Site)).DistinctBy(spec => spec.Key).ToArray();

            specs.Should().NotBeEmpty(profile.Key);
            PassTheChecks(specs);
        }
    }

    [Fact]
    public async Task EnsureAsync_ShouldFailNamingTheKey_WhenOcharoSourceIsNotStored()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var spec = OcharoSpecs(includeInstagram: false, ["afisha"]).First();

        var failure = Error(await new SyncedSources(registry).Ocharo(OcharoDelivery(registry)).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{spec.Key.Value}'").And.Contain("package is not loaded");
        await NothingWrittenAsync(registry);
    }

    [Fact]
    public async Task EnsureAsync_ShouldFailNamingTheKey_WhenOcharoSourceIsStoredButNotAccepted()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var synced = new SyncedSources(registry);
        await synced.SyncOcharoAsync(OcharoRegisteredSources.Current);
        synced.Eligible.Publish([]);
        var planned = (await registry.GetAllPipelinesAsync()).ValueOrThrow();
        var spec = OcharoSpecs(includeInstagram: false, ["afisha"]).First();

        var failure = Error(await synced.Ocharo(OcharoDelivery(registry)).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{spec.Key.Value}'").And.Contain("package is not loaded");
        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Should().ContainSingle("the stored source is untouched");
        (await registry.GetAllTenantsAsync()).ValueOrThrow().Should().BeEmpty();
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().BeEquivalentTo(planned, "the planned pipelines are untouched");
    }

    [Fact]
    public async Task EnsureAsync_ShouldFailNamingTheKey_WhenMarketplaceSourceIsNotStored()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        string key = MarketplaceProvisioner.SpecOf(MarketplaceProfiles.Haven.Searches[0].Site).Key.Value;

        var failure = Error(await new SyncedSources(registry).Marketplace(MarketplaceDelivery(registry), registered: EverySource.Marketplace)
            .EnsureAsync(MarketplaceProfiles.Haven));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{key}'").And.Contain("package is not loaded");
        await NothingWrittenAsync(registry);
    }

    [Fact]
    public async Task EnsureAsync_ShouldFailNamingTheKey_WhenMarketplaceSourceIsStoredButNotAccepted()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var synced = new SyncedSources(registry);
        await synced.SyncMarketplaceAsync(EverySource.Marketplace);
        synced.Eligible.Publish([]);
        var planned = (await registry.GetAllPipelinesAsync()).ValueOrThrow();
        string key = MarketplaceProvisioner.SpecOf(MarketplaceProfiles.Haven.Searches[0].Site).Key.Value;

        var failure = Error(await synced.Marketplace(MarketplaceDelivery(registry), registered: EverySource.Marketplace).EnsureAsync(MarketplaceProfiles.Haven));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{key}'").And.Contain("package is not loaded");
        (await registry.GetAllTenantsAsync()).ValueOrThrow().Should().BeEmpty();
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().BeEquivalentTo(planned, "the planned pipelines are untouched");
    }

    [Fact]
    public async Task EnsureAsync_ShouldFail_WhenAcceptedSourceHasSameAddressUnderAnotherKey()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var synced = new SyncedSources(registry);
        var spec = OcharoSpecs(includeInstagram: false, ["afisha"]).First();
        var publisher = await registry.PublisherKeyAsync("afisha");
        var legacy = (await registry.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = spec with { Key = new ContentSourceKey("afisha_legacy"), ContentPublisherKey = publisher },
        })).ValueOrThrow();
        synced.Eligible.Publish([legacy.Id]);

        var failure = Error(await synced.Ocharo(OcharoDelivery(registry)).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Message.Should().Contain($"'{spec.Key.Value}'", "an accepted source at the same address under another key is no substitute");
        (await registry.GetAllTenantsAsync()).ValueOrThrow().Should().BeEmpty();
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().BeEmpty();
    }

    private static async Task NothingWrittenAsync(FakeRegistrationBroker registry)
    {
        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Should().BeEmpty("a refused setup stores no source");
        (await registry.GetAllContentPublishersAsync()).ValueOrThrow().Should().BeEmpty("a refused setup stores no publisher");
        (await registry.GetAllTenantsAsync()).ValueOrThrow().Should().BeEmpty("a refused setup registers no tenant");
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().BeEmpty("a refused setup declares no pipeline");
    }

    private static ContentSourceSpec[] OcharoSpecs(bool includeInstagram, IEnumerable<string> publisherIds)
    {
        var catalog = OcharoContentSourceRegistry.Current;

        return
        [
            .. catalog.Routes(includeInstagram, publisherIds.ToHashSet(StringComparer.Ordinal))
                .Select(route => OcharoContentSourceProvisioner.SpecOf(route)!)
                .DistinctBy(spec => spec.Key),
        ];
    }

    private static void PassTheChecks(IEnumerable<ContentSourceSpec> specs)
    {
        ContentSourceRegistrationChecks.DeclarationsValid(specs.Select(spec => new ContentSourceRegistration { Spec = spec })).Should().BeEmpty();
    }

    private static FakeDeliveryBroker OcharoDelivery(FakeRegistrationBroker registry)
    {
        return new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
    }

    private static FakeDeliveryBroker MarketplaceDelivery(FakeRegistrationBroker registry)
    {
        return new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new MarketplaceListingFilter()]);
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure failure
            ? failure.Error : throw new Xunit.Sdk.XunitException("Expected a failure.");
    }
}
