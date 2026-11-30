using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Harvest.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Ocharo;

namespace HarvestAdapters.Tests.Unit.Ocharo;

/// <summary>The rule "every source belongs to a group, even a lone one", for the sources the Ocharo registry sets up
/// (<c>engineering/development/source-catalog.md</c> § Every source has a group). Sources added at runtime, such as a
/// user's own feed, are outside it.</summary>
public sealed class OcharoSourceGroupRuleTests
{
    [Fact]
    public void Every_registry_route_belongs_to_a_publisher_group_with_a_name()
    {
        var registry = OcharoSourceRegistry.Current;

        Ungrouped(registry).Should().BeEmpty("every source the registry sets up must declare a group with a name; these declare none");
        registry.Routes(includeInstagram: true, AllGroupIds(registry)).Should().NotBeEmpty();
    }

    [Fact]
    public void Every_default_preset_seed_is_a_route_of_a_publisher_group_with_a_name()
    {
        var registry = OcharoSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, AllGroupIds(registry)).ToArray();
        var presets = OcharoSourcePreset.All.Append(OcharoSourcePreset.Instagram).ToArray();

        var orphans = presets.SelectMany(preset => preset.Seeds.Select(seed => (preset, seed)))
            .Where(entry => routes.FirstOrDefault(route => route.Profile.Key == entry.preset.Key && route.Channel.PipelineUrl == entry.seed)
                is not { Group.Name: { } name } || string.IsNullOrWhiteSpace(name))
            .Select(entry => $"{entry.preset.Key} {entry.seed}").ToArray();

        presets.Should().NotBeEmpty();
        orphans.Should().BeEmpty("every preset seed must come from a registry group; these have none");
    }

    [Fact]
    public void The_check_names_the_source_whose_group_has_no_name()
    {
        var registry = OcharoSourceRegistry.Current;
        var broken = registry with
        {
            Groups = [.. registry.Groups.Select(group => group.Id == "afisha" ? group with { Name = "  " } : group)],
        };

        var ungrouped = Ungrouped(broken);

        ungrouped.Should().NotBeEmpty().And.OnlyContain(entry => entry.StartsWith("afisha/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Setup_gives_every_source_it_creates_a_group_the_container_holds()
    {
        var registry = new FakeRegistrationBroker();
        var registryData = OcharoSourceRegistry.Current;
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true,
            groupIds: [.. registryData.Routes(includeInstagram: true, AllGroupIds(registryData)).Select(route => route.Group.Id).Distinct()]));

        var sources = Value(await registry.ListSourcesAsync(setup.ContainerId));
        var groups = Value(await registry.ListSourceGroupsAsync(setup.ContainerId)).Select(group => group.Id).ToHashSet();

        sources.Should().NotBeEmpty();
        sources.Where(source => source.GroupId is not { } id || !groups.Contains(id)).Select(Describe)
            .Should().BeEmpty("every source setup creates must be in a group; these are not");
    }

    [Fact]
    public async Task Setup_puts_an_existing_ungrouped_source_in_its_group_and_never_replaces_a_group_it_has()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = Provisioner(registry);
        var setup = Value(await provisioner.EnsureAsync(groupIds: ["afisha"]));
        Guid sourceId = setup.Sources[0].SourceId;
        string publisherName = OcharoSourceRegistry.Current.Groups.Single(item => item.Id == "afisha").Name;
        var publisher = Value(await registry.ListSourceGroupsAsync(setup.ContainerId)).Single(group => group.Name == publisherName);

        Value(await registry.UpdateSourceAsync(sourceId, new() { ClearGroup = true }));

        Value(await registry.GetSourceAsync(sourceId)).GroupId.Should().BeNull();

        Value(await provisioner.EnsureAsync(groupIds: ["afisha"]));

        Value(await registry.GetSourceAsync(sourceId)).GroupId.Should().Be(publisher.Id, "setup fills a null group");

        var operatorGroup = Value(await registry.DeclareSourceGroupAsync(new() { ContainerId = setup.ContainerId, Name = "Operator's own group" }));
        Value(await registry.UpdateSourceAsync(sourceId, new() { GroupId = operatorGroup.Id }));
        Value(await provisioner.EnsureAsync(groupIds: ["afisha"]));

        Value(await registry.GetSourceAsync(sourceId)).GroupId.Should().Be(operatorGroup.Id, "setup never overwrites a group");
    }

    [Fact]
    public async Task Each_lone_instagram_profile_is_a_group_of_one_that_setup_declares_by_its_name()
    {
        var registry = new FakeRegistrationBroker();
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true, groupIds: ["sandiq-uz", "zanmakon", "gorod24-tashkent"]));

        var groups = Value(await registry.ListSourceGroupsAsync(setup.ContainerId));
        var sources = Value(await registry.ListSourcesAsync(setup.ContainerId));

        groups.Select(group => group.Name).Should().BeEquivalentTo("SANDIQ concept store", "ZANMAKON cultural hub", "Gorod 24 Tashkent");
        sources.Select(source => (source.Family, source.Handle, source.Name)).Should().BeEquivalentTo(
        [
            (SourceFamily.Instagram, "sandiq_uz", "SANDIQ concept store"), (SourceFamily.Instagram, "zanmakon", "ZANMAKON cultural hub"),
            (SourceFamily.Instagram, "gorod24_tashkent", "Gorod 24 Tashkent"),
        ]);
        sources.Should().OnlyContain(source => groups.Any(group => group.Id == source.GroupId));
        sources.Select(source => source.GroupId).Distinct().Should().HaveCount(3, "each profile is a group of its own");
    }

    [Fact]
    public async Task A_publisher_with_a_planned_website_and_an_instagram_profile_sets_up_the_profile_in_its_group()
    {
        var registry = new FakeRegistrationBroker();
        var group = OcharoSourceRegistry.Current.Groups.Single(item => item.Id == "cca-tashkent");

        group.Channels.Should().HaveCount(2);
        group.Channels.Single(channel => channel.Primary).Mode.Should().Be("planned", "no reader serves the website yet, so it sets up nothing");
        group.Channels.Single(channel => channel.Mode == "provider").Setup.Should().Be("selected");
        var setup = Value(await Provisioner(registry).EnsureAsync(includeInstagram: true, groupIds: ["cca-tashkent"]));

        var groups = Value(await registry.ListSourceGroupsAsync(setup.ContainerId));
        var sources = Value(await registry.ListSourcesAsync(setup.ContainerId));

        var declared = groups.Should().ContainSingle().Subject;
        declared.Name.Should().Be("CCA Tashkent");
        var source = sources.Should().ContainSingle().Subject;
        (source.Family, source.Handle, source.Name).Should().Be((SourceFamily.Instagram, "cca_tashkent", "CCA Tashkent Instagram"));
        source.GroupId.Should().Be(declared.Id);
    }

    private static IReadOnlySet<string> AllGroupIds(OcharoSourceRegistry registry) => registry.Groups.Select(group => group.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>Lists the registry routes whose group declares no usable name, as <c>group/channel (seed)</c>.</summary>
    private static string[] Ungrouped(OcharoSourceRegistry registry) =>
    [
        .. registry.Routes(includeInstagram: true, AllGroupIds(registry))
            .Where(route => string.IsNullOrWhiteSpace(route.Group.Name) || route.Group.Name.Trim().Length > 200)
            .Select(route => $"{route.Group.Id}/{route.Channel.Id} ({route.Channel.PipelineUrl})"),
    ];

    private static string Describe(SourceModel source) => $"{source.Family}/{source.Handle}";

    private static OcharoSourceProvisioner Provisioner(FakeRegistrationBroker registry) =>
        new(registry, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]));

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
