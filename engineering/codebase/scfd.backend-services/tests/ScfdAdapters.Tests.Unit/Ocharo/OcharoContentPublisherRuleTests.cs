using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Ocharo;

/// <summary>The rule "every source belongs to a publisher" for the sources the Ocharo registry sets up.</summary>
public sealed class OcharoContentPublisherRuleTests
{
    [Fact]
    public void Every_registry_route_belongs_to_a_publisher_publisher_with_a_name()
    {
        var registry = OcharoContentSourceRegistry.Current;

        WithoutPublisher(registry).Should().BeEmpty("every source the registry sets up must declare a publisher with a name; these declare none");
        registry.Routes(includeInstagram: true, AllPublisherIds(registry)).Should().NotBeEmpty();
    }

    [Fact]
    public void Every_default_preset_seed_is_a_route_of_a_publisher_publisher_with_a_name()
    {
        var registry = OcharoContentSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, AllPublisherIds(registry)).ToArray();
        var presets = OcharoContentSourcePreset.All.Append(OcharoContentSourcePreset.Instagram).ToArray();

        var orphans = presets.SelectMany(preset => preset.Seeds.Select(seed => (preset, seed)))
            .Where(entry => routes.FirstOrDefault(route => route.Profile.Key == entry.preset.Key && route.Channel.PipelineUrl == entry.seed)
                is not { ContentPublisher.Name: { } name } || string.IsNullOrWhiteSpace(name))
            .Select(entry => $"{entry.preset.Key} {entry.seed}").ToArray();

        presets.Should().NotBeEmpty();
        orphans.Should().BeEmpty("every preset seed must come from a registry publisher; these have none");
    }

    [Fact]
    public void The_check_names_the_source_whose_publisher_has_no_name()
    {
        var registry = OcharoContentSourceRegistry.Current;
        var broken = registry with
        {
            ContentPublishers = [.. registry.ContentPublishers.Select(publisher => publisher.Id == "afisha" ? publisher with { Name = "  " } : publisher)],
        };

        var unnamed = WithoutPublisher(broken);

        unnamed.Should().NotBeEmpty().And.OnlyContain(entry => entry.StartsWith("afisha/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Setup_gives_every_source_it_creates_a_publisher_the_container_holds()
    {
        var registry = new FakeRegistrationBroker();
        var registryData = OcharoContentSourceRegistry.Current;
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true,
            contentPublisherIds: [.. registryData.Routes(includeInstagram: true, AllPublisherIds(registryData)).Select(route => route.ContentPublisher.Id).Distinct()]));

        var sources = Value(await registry.ListContentSourcesAsync());
        var publishers = Value(await registry.ListContentPublishersAsync()).Select(publisher => publisher.Id).ToHashSet();

        sources.Should().NotBeEmpty();
        sources.Where(source => !publishers.Contains(source.ContentPublisherId)).Select(Describe)
            .Should().BeEmpty("every source setup creates must be in a publisher; these are not");
    }

    [Fact]
    public async Task Each_lone_instagram_profile_is_a_publisher_of_one_that_setup_declares_by_its_name()
    {
        var registry = new FakeRegistrationBroker();
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true, contentPublisherIds: ["sandiq_uz", "zanmakon", "gorod24_tashkent"]));

        var publishers = Value(await registry.ListContentPublishersAsync());
        var sources = Value(await registry.ListContentSourcesAsync());

        publishers.Select(publisher => publisher.Name).Should().BeEquivalentTo("SANDIQ concept store", "ZANMAKON cultural hub", "Gorod 24 Tashkent");
        sources.Select(source => (source.PlatformInstanceType, source.Url.AbsolutePath.Trim('/'), source.Name)).Should().BeEquivalentTo(
        [
            (PlatformInstanceType.Instagram, "sandiq_uz", "SANDIQ concept store"), (PlatformInstanceType.Instagram, "zanmakon", "ZANMAKON cultural hub"),
            (PlatformInstanceType.Instagram, "gorod24_tashkent", "Gorod 24 Tashkent"),
        ]);
        sources.Should().OnlyContain(source => publishers.Any(publisher => publisher.Id == source.ContentPublisherId));
        sources.Select(source => source.ContentPublisherId).Distinct().Should().HaveCount(3, "each profile is a publisher of its own");
    }

    [Fact]
    public async Task A_publisher_with_a_planned_website_and_an_instagram_profile_sets_up_the_profile_in_its_publisher()
    {
        var registry = new FakeRegistrationBroker();
        var publisher = OcharoContentSourceRegistry.Current.ContentPublishers.Single(item => item.Id == "cca_tashkent");

        publisher.Channels.Should().HaveCount(2);
        publisher.Channels.Single(channel => channel.Primary).Mode.Should().Be("planned", "no reader serves the website yet, so it sets up nothing");
        publisher.Channels.Single(channel => channel.Mode == "provider").Setup.Should().Be("selected");
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true, contentPublisherIds: ["cca_tashkent"]));

        var publishers = Value(await registry.ListContentPublishersAsync());
        var sources = Value(await registry.ListContentSourcesAsync());

        var declared = publishers.Should().ContainSingle().Subject;
        declared.Name.Should().Be("CCA Tashkent");
        var source = sources.Should().ContainSingle().Subject;
        (source.PlatformInstanceType, source.Url.AbsolutePath.Trim('/'), source.Name).Should().Be((PlatformInstanceType.Instagram, "cca_tashkent", "CCA Tashkent Instagram"));
        source.ContentPublisherId.Should().Be(declared.Id);
    }

    [Fact]
    public async Task Setup_keys_a_publisher_by_its_registry_id_and_reuses_the_key_under_any_name()
    {
        var registry = new FakeRegistrationBroker();
        var kept = Value(await registry.DeclareContentPublisherAsync(new() { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey("afisha"), Name = "Our Afisha", Description = "Our event listings." }));

        Value(await Provisioner(registry).EnsureAsync(contentPublisherIds: ["afisha", "caex"]));

        var publishers = Value(await registry.ListContentPublishersAsync());
        publishers.Select(publisher => publisher.Key).Should().BeEquivalentTo("afisha", "caex");
        Value(await registry.ListContentSourcesAsync()).Should().Contain(source => source.ContentPublisherId == kept.Id);
    }

    private static IReadOnlySet<string> AllPublisherIds(OcharoContentSourceRegistry registry) => registry.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>Lists the routes whose publisher declares no usable name, as <c>publisher/channel (seed)</c>.</summary>
    private static string[] WithoutPublisher(OcharoContentSourceRegistry registry) =>
    [
        .. registry.Routes(includeInstagram: true, AllPublisherIds(registry))
            .Where(route => string.IsNullOrWhiteSpace(route.ContentPublisher.Name) || route.ContentPublisher.Name.Trim().Length > 200)
            .Select(route => $"{route.ContentPublisher.Id}/{route.Channel.Id} ({route.Channel.PipelineUrl})"),
    ];

    private static string Describe(ContentSourceModel source) => $"{source.PlatformInstanceType}/{source.Url.AbsolutePath.Trim('/')}";

    private static OcharoContentSourceProvisioner Provisioner(FakeRegistrationBroker registry) =>
        new(registry, new FakeContentSourceDeclarations(registry), new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]), registered: EverySource.Ocharo);

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
