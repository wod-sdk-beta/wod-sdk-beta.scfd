using AwesomeAssertions;
using Scfd.Tests.Shared;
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
    public void Every_spec_of_the_ocharo_registry_passes_the_declaration_checks()
    {
        var specs = OcharoSpecs(includeInstagram: true, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id));

        specs.Select(spec => spec.PlatformInstanceType).Distinct()
            .Should().Contain([PlatformInstanceType.Other, PlatformInstanceType.Telegram, PlatformInstanceType.Instagram]);
        PassTheChecks(specs);
    }

    [Fact]
    public void The_teplo_fest_and_store_instagram_specs_are_keyed_under_the_teplo_publisher_and_pass_the_checks()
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
    public void Instagram_specs_come_only_when_the_setup_asks_for_instagram()
    {
        var withoutInstagram = OcharoSpecs(includeInstagram: false, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id));
        var withInstagram = OcharoSpecs(includeInstagram: true, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id));

        withoutInstagram.Should().NotBeEmpty().And.NotContain(spec => spec.PlatformInstanceType == PlatformInstanceType.Instagram);
        withInstagram.Where(spec => spec.PlatformInstanceType == PlatformInstanceType.Instagram).Select(spec => spec.Url.AbsolutePath.Trim('/'))
            .Should().Contain(["teplofest", "teplostore_2022"]);
    }

    [Fact]
    public void Every_spec_of_every_marketplace_profile_passes_the_declaration_checks()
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
    public async Task Ocharo_setup_fails_naming_the_key_when_its_source_is_not_stored()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var spec = OcharoSpecs(includeInstagram: false, ["afisha"]).First();

        var failure = Error(await new SyncedSources(registry).Ocharo(OcharoDelivery(registry)).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{spec.Key.Value}'").And.Contain("package is not loaded");
        await NothingWrittenAsync(registry);
    }

    [Fact]
    public async Task Ocharo_setup_fails_naming_the_key_when_its_source_is_stored_but_this_host_did_not_accept_it()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var synced = new SyncedSources(registry);
        await synced.SyncOcharoAsync(OcharoRegisteredSources.Current);
        synced.Eligible.Publish([]);
        var planned = Value(await registry.ListPipelinesAsync());
        var spec = OcharoSpecs(includeInstagram: false, ["afisha"]).First();

        var failure = Error(await synced.Ocharo(OcharoDelivery(registry)).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{spec.Key.Value}'").And.Contain("package is not loaded");
        Value(await registry.ListContentSourcesAsync()).Should().ContainSingle("the stored source is untouched");
        Value(await registry.ListTenantsAsync()).Should().BeEmpty();
        Value(await registry.ListPipelinesAsync()).Should().BeEquivalentTo(planned, "the planned pipelines are untouched");
    }

    [Fact]
    public async Task Marketplace_setup_fails_naming_the_key_when_its_source_is_not_stored()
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
    public async Task Marketplace_setup_fails_naming_the_key_when_its_source_is_stored_but_this_host_did_not_accept_it()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var synced = new SyncedSources(registry);
        await synced.SyncMarketplaceAsync(EverySource.Marketplace);
        synced.Eligible.Publish([]);
        var planned = Value(await registry.ListPipelinesAsync());
        string key = MarketplaceProvisioner.SpecOf(MarketplaceProfiles.Haven.Searches[0].Site).Key.Value;

        var failure = Error(await synced.Marketplace(MarketplaceDelivery(registry), registered: EverySource.Marketplace).EnsureAsync(MarketplaceProfiles.Haven));

        failure.Type.Should().Be(AppErrorType.Conflict);
        failure.Message.Should().Contain($"'{key}'").And.Contain("package is not loaded");
        Value(await registry.ListTenantsAsync()).Should().BeEmpty();
        Value(await registry.ListPipelinesAsync()).Should().BeEquivalentTo(planned, "the planned pipelines are untouched");
    }

    [Fact]
    public async Task Setup_looks_a_source_up_by_its_key_and_never_by_its_address()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var synced = new SyncedSources(registry);
        var spec = OcharoSpecs(includeInstagram: false, ["afisha"]).First();
        var publisher = await registry.PublisherKeyAsync("afisha");
        var legacy = Value(await registry.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = spec with { Key = new ContentSourceKey("afisha_legacy"), ContentPublisherKey = publisher },
        }));
        synced.Eligible.Publish([legacy.Id]);

        var failure = Error(await synced.Ocharo(OcharoDelivery(registry)).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Message.Should().Contain($"'{spec.Key.Value}'", "an accepted source at the same address under another key is no substitute");
        Value(await registry.ListTenantsAsync()).Should().BeEmpty();
        Value(await registry.ListPipelinesAsync()).Should().BeEmpty();
    }

    private static async Task NothingWrittenAsync(FakeRegistrationBroker registry)
    {
        Value(await registry.ListContentSourcesAsync()).Should().BeEmpty("a refused setup stores no source");
        Value(await registry.ListContentPublishersAsync()).Should().BeEmpty("a refused setup stores no publisher");
        Value(await registry.ListTenantsAsync()).Should().BeEmpty("a refused setup registers no tenant");
        Value(await registry.ListPipelinesAsync()).Should().BeEmpty("a refused setup declares no pipeline");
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

    private static void PassTheChecks(IEnumerable<ContentSourceSpec> specs) =>
        ContentSourceRegistrationChecks.DeclarationsValid(specs.Select(spec => new ContentSourceRegistration { Spec = spec })).Should().BeEmpty();

    private static FakeDeliveryBroker OcharoDelivery(FakeRegistrationBroker registry) =>
        new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);

    private static FakeDeliveryBroker MarketplaceDelivery(FakeRegistrationBroker registry) =>
        new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new MarketplaceListingFilter()]);

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure
        ? failure.Error : throw new Xunit.Sdk.XunitException("Expected a failure.");
}
