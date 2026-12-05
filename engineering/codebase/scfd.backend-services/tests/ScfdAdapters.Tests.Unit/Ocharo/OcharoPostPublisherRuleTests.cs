using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Ocharo;

namespace ScfdAdapters.Tests.Unit.Ocharo;

/// <summary>The rule "every source belongs to a publisher, even a lone one", for the sources the Ocharo registry sets up
/// (<c>engineering/development/source-catalog.md</c> § Every source has a publisher). Sources added at runtime, such as a
/// user's own feed, are outside it.</summary>
public sealed class OcharoPostPublisherRuleTests
{
    [Fact]
    public void Every_registry_route_belongs_to_a_publisher_publisher_with_a_name()
    {
        var registry = OcharoPostSourceRegistry.Current;

        WithoutPublisher(registry).Should().BeEmpty("every source the registry sets up must declare a publisher with a name; these declare none");
        registry.Routes(includeInstagram: true, AllPublisherIds(registry)).Should().NotBeEmpty();
    }

    [Fact]
    public void Every_default_preset_seed_is_a_route_of_a_publisher_publisher_with_a_name()
    {
        var registry = OcharoPostSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, AllPublisherIds(registry)).ToArray();
        var presets = OcharoPostSourcePreset.All.Append(OcharoPostSourcePreset.Instagram).ToArray();

        var orphans = presets.SelectMany(preset => preset.Seeds.Select(seed => (preset, seed)))
            .Where(entry => routes.FirstOrDefault(route => route.Profile.Key == entry.preset.Key && route.Channel.PipelineUrl == entry.seed)
                is not { PostPublisher.Name: { } name } || string.IsNullOrWhiteSpace(name))
            .Select(entry => $"{entry.preset.Key} {entry.seed}").ToArray();

        presets.Should().NotBeEmpty();
        orphans.Should().BeEmpty("every preset seed must come from a registry publisher; these have none");
    }

    [Fact]
    public void The_check_names_the_source_whose_publisher_has_no_name()
    {
        var registry = OcharoPostSourceRegistry.Current;
        var broken = registry with
        {
            PostPublishers = [.. registry.PostPublishers.Select(publisher => publisher.Id == "afisha" ? publisher with { Name = "  " } : publisher)],
        };

        var unnamed = WithoutPublisher(broken);

        unnamed.Should().NotBeEmpty().And.OnlyContain(entry => entry.StartsWith("afisha/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Setup_gives_every_source_it_creates_a_publisher_the_container_holds()
    {
        var registry = new FakeRegistrationBroker();
        var registryData = OcharoPostSourceRegistry.Current;
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true,
            postPublisherIds: [.. registryData.Routes(includeInstagram: true, AllPublisherIds(registryData)).Select(route => route.PostPublisher.Id).Distinct()]));

        var sources = Value(await registry.ListPostSourcesAsync());
        var publishers = Value(await registry.ListPostPublishersAsync()).Select(publisher => publisher.Id).ToHashSet();

        sources.Should().NotBeEmpty();
        sources.Where(source => source.PostPublisherId is not { } id || !publishers.Contains(id)).Select(Describe)
            .Should().BeEmpty("every source setup creates must be in a publisher; these are not");
    }

    [Fact]
    public async Task Setup_files_an_existing_source_under_its_publisher_and_never_replaces_one_it_has()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = Provisioner(registry);
        var setup = Value(await provisioner.EnsureAsync(postPublisherIds: ["afisha"]));
        Guid postSourceId = setup.PostSources[0].PostSourceId;
        string publisherName = OcharoPostSourceRegistry.Current.PostPublishers.Single(item => item.Id == "afisha").Name;
        var publisher = Value(await registry.ListPostPublishersAsync()).Single(publisher => publisher.Name == publisherName);

        Value(await registry.UpdatePostSourceAsync(postSourceId, new() { ClearPostPublisher = true }));

        Value(await registry.GetPostSourceAsync(postSourceId)).PostPublisherId.Should().BeNull();

        Value(await provisioner.EnsureAsync(postPublisherIds: ["afisha"]));

        Value(await registry.GetPostSourceAsync(postSourceId)).PostPublisherId.Should().Be(publisher.Id, "setup fills a null publisher");

        var operatorPublisher = Value(await registry.DeclarePostPublisherAsync(new() { Name = "Operator's own publisher" }));
        Value(await registry.UpdatePostSourceAsync(postSourceId, new() { PostPublisherId = operatorPublisher.Id }));
        Value(await provisioner.EnsureAsync(postPublisherIds: ["afisha"]));

        Value(await registry.GetPostSourceAsync(postSourceId)).PostPublisherId.Should().Be(operatorPublisher.Id, "setup never overwrites a publisher");
    }

    [Fact]
    public async Task Each_lone_instagram_profile_is_a_publisher_of_one_that_setup_declares_by_its_name()
    {
        var registry = new FakeRegistrationBroker();
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true, postPublisherIds: ["sandiq-uz", "zanmakon", "gorod24-tashkent"]));

        var publishers = Value(await registry.ListPostPublishersAsync());
        var sources = Value(await registry.ListPostSourcesAsync());

        publishers.Select(publisher => publisher.Name).Should().BeEquivalentTo("SANDIQ concept store", "ZANMAKON cultural hub", "Gorod 24 Tashkent");
        sources.Select(source => (source.Family, source.Handle, source.Name)).Should().BeEquivalentTo(
        [
            (PostSourceFamily.Instagram, "sandiq_uz", "SANDIQ concept store"), (PostSourceFamily.Instagram, "zanmakon", "ZANMAKON cultural hub"),
            (PostSourceFamily.Instagram, "gorod24_tashkent", "Gorod 24 Tashkent"),
        ]);
        sources.Should().OnlyContain(source => publishers.Any(publisher => publisher.Id == source.PostPublisherId));
        sources.Select(source => source.PostPublisherId).Distinct().Should().HaveCount(3, "each profile is a publisher of its own");
    }

    [Fact]
    public async Task A_publisher_with_a_planned_website_and_an_instagram_profile_sets_up_the_profile_in_its_publisher()
    {
        var registry = new FakeRegistrationBroker();
        var publisher = OcharoPostSourceRegistry.Current.PostPublishers.Single(item => item.Id == "cca-tashkent");

        publisher.Channels.Should().HaveCount(2);
        publisher.Channels.Single(channel => channel.Primary).Mode.Should().Be("planned", "no reader serves the website yet, so it sets up nothing");
        publisher.Channels.Single(channel => channel.Mode == "provider").Setup.Should().Be("selected");
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true, postPublisherIds: ["cca-tashkent"]));

        var publishers = Value(await registry.ListPostPublishersAsync());
        var sources = Value(await registry.ListPostSourcesAsync());

        var declared = publishers.Should().ContainSingle().Subject;
        declared.Name.Should().Be("CCA Tashkent");
        var source = sources.Should().ContainSingle().Subject;
        (source.Family, source.Handle, source.Name).Should().Be((PostSourceFamily.Instagram, "cca_tashkent", "CCA Tashkent Instagram"));
        source.PostPublisherId.Should().Be(declared.Id);
    }

    [Fact]
    public async Task Setup_keys_a_publisher_by_its_registry_id_and_reuses_the_key_under_any_name()
    {
        var registry = new FakeRegistrationBroker();
        var kept = Value(await registry.DeclarePostPublisherAsync(new() { Key = "afisha", Name = "Our Afisha" }));

        Value(await Provisioner(registry).EnsureAsync(postPublisherIds: ["afisha", "caex"]));

        var publishers = Value(await registry.ListPostPublishersAsync());
        publishers.Select(publisher => publisher.Key).Should().BeEquivalentTo("afisha", "caex");
        Value(await registry.ListPostSourcesAsync()).Should().Contain(source => source.PostPublisherId == kept.Id);
    }

    private static IReadOnlySet<string> AllPublisherIds(OcharoPostSourceRegistry registry) => registry.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>Lists the registry routes whose publisher declares no usable name, as <c>publisher/channel (seed)</c>.</summary>
    private static string[] WithoutPublisher(OcharoPostSourceRegistry registry) =>
    [
        .. registry.Routes(includeInstagram: true, AllPublisherIds(registry))
            .Where(route => string.IsNullOrWhiteSpace(route.PostPublisher.Name) || route.PostPublisher.Name.Trim().Length > 200)
            .Select(route => $"{route.PostPublisher.Id}/{route.Channel.Id} ({route.Channel.PipelineUrl})"),
    ];

    private static string Describe(PostSourceModel source) => $"{source.Family}/{source.Handle}";

    private static OcharoPostSourceProvisioner Provisioner(FakeRegistrationBroker registry) =>
        new(registry, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]));

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
