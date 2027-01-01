using AwesomeAssertions;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Ocharo;

/// <summary>The rule "every source belongs to a publisher" for the sources the Ocharo registry sets up.</summary>
public sealed class OcharoContentPublisherRuleTests
{
    [Fact]
    public void WithoutPublisher_ShouldBeEmpty_WhenEveryRegistryRouteIsChecked()
    {
        var registry = OcharoContentSourceRegistry.Current;

        WithoutPublisher(registry).Should().BeEmpty("every source the registry sets up must declare a publisher with a name; these declare none");
        registry.Routes(includeInstagram: true, AllPublisherIds(registry)).Should().NotBeEmpty();
    }

    [Fact]
    public void Routes_ShouldHoldEveryPresetSeedUnderANamedPublisher_WhenEveryPublisherIsSelected()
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
    public void WithoutPublisher_ShouldNameTheSources_WhenTheirPublisherHasABlankName()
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
    public void SpecOf_ShouldBuildSpecUnderARegistryPublisherForEveryRoute()
    {
        var registry = OcharoContentSourceRegistry.Current;
        var publishers = registry.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);
        var routes = registry.Routes(includeInstagram: true, AllPublisherIds(registry)).ToArray();

        routes.Should().NotBeEmpty();
        routes.Select(route => OcharoContentSourceProvisioner.SpecOf(route)).Should().OnlyContain(spec => spec != null
            && publishers.Contains(spec.ContentPublisherKey.Value), "every source a setup looks up belongs to a publisher of the registry");
    }

    [Fact]
    public void SpecOf_ShouldCarryThePublisherName_WhenPublisherIsALoneInstagramProfile()
    {
        var registry = OcharoContentSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, new HashSet<string> { "sandiq_uz", "zanmakon", "gorod24_tashkent" }).ToArray();
        var specs = routes.Select(route => OcharoContentSourceProvisioner.SpecOf(route)!).ToArray();

        routes.Select(route => route.ContentPublisher.Name).Should().BeEquivalentTo("SANDIQ concept store", "ZANMAKON cultural hub", "Gorod 24 Tashkent");
        specs.Select(spec => (spec.PlatformInstanceType, spec.Url.AbsolutePath.Trim('/'), spec.Name)).Should().BeEquivalentTo(
        [
            (PlatformInstanceType.Instagram, "sandiq_uz", "SANDIQ concept store"), (PlatformInstanceType.Instagram, "zanmakon", "ZANMAKON cultural hub"),
            (PlatformInstanceType.Instagram, "gorod24_tashkent", "Gorod 24 Tashkent"),
        ]);
        specs.Select(spec => spec.ContentPublisherKey).Distinct().Should().HaveCount(3, "each profile is a publisher of its own");
    }

    [Fact]
    public void SpecOf_ShouldKeyTheProfileUnderItsPublisher_WhenItsWebsiteChannelIsPlanned()
    {
        var registry = OcharoContentSourceRegistry.Current;
        var publisher = registry.ContentPublishers.Single(item => item.Id == "cca_tashkent");

        publisher.Channels.Should().HaveCount(2);
        publisher.Channels.Single(channel => channel.Primary).Mode.Should().Be("planned", "no reader serves the website yet, so it sets up nothing");
        publisher.Channels.Single(channel => channel.Mode == "provider").Setup.Should().Be("selected");

        var route = registry.Routes(includeInstagram: true, new HashSet<string> { "cca_tashkent" }).Should().ContainSingle().Subject;
        var spec = OcharoContentSourceProvisioner.SpecOf(route)!;

        publisher.Name.Should().Be("CCA Tashkent");
        (spec.PlatformInstanceType, spec.Url.AbsolutePath.Trim('/'), spec.Name, spec.ContentPublisherKey.Value)
            .Should().Be((PlatformInstanceType.Instagram, "cca_tashkent", "CCA Tashkent Instagram", "cca_tashkent"));
    }

    private static IReadOnlySet<string> AllPublisherIds(OcharoContentSourceRegistry registry)
    {
        return registry.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Lists the routes whose publisher declares no usable name, as <c>publisher/channel (seed)</c>.</summary>
    private static string[] WithoutPublisher(OcharoContentSourceRegistry registry)
    {
        return
        [
            .. registry.Routes(includeInstagram: true, AllPublisherIds(registry))
                .Where(route => string.IsNullOrWhiteSpace(route.ContentPublisher.Name) || route.ContentPublisher.Name.Trim().Length > 200)
                .Select(route => $"{route.ContentPublisher.Id}/{route.Channel.Id} ({route.Channel.PipelineUrl})"),
        ];
    }
}
