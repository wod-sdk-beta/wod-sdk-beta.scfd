using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Harvest.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;

namespace HarvestAdapters.Tests.Unit.Marketplace;

/// <summary>The rule "every source belongs to a group, even a lone one", for the sources a marketplace profile sets up
/// (<c>engineering/development/source-catalog.md</c> § Every source has a group): each site declares a group named after its
/// publisher brand, and setup puts the site's source in it. A site-less source registered by hand is outside the rule.</summary>
public sealed class MarketplaceSourceGroupRuleTests
{
    [Fact]
    public void Every_search_of_every_profile_is_on_a_site_that_declares_a_group()
    {
        MarketplaceProfiles.All.Should().NotBeEmpty();

        Ungrouped(MarketplaceProfiles.All).Should().BeEmpty("every marketplace source must declare a group; these declare none");
    }

    [Fact]
    public void The_check_names_the_source_that_declares_no_group()
    {
        var profile = MarketplaceProfiles.Haven with
        {
            Searches = [.. MarketplaceProfiles.Haven.Searches.Select(search => search.Site == MarketplaceSite.Joymee
                ? search with { Site = MarketplaceSite.Joymee with { Group = " " } } : search)],
        };

        Ungrouped([profile]).Should().Equal("haven/joymee-apartments-rent (joymee-uz)");
    }

    [Fact]
    public async Task Setup_puts_every_site_source_in_a_group_named_after_its_brand_and_declares_no_short_name()
    {
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            var registry = new FakeRegistrationBroker();
            var setup = Value(await Provisioner(registry).EnsureAsync(profile));

            var sources = Value(await registry.ListSourcesAsync(setup.ContainerId));
            var groups = Value(await registry.ListSourceGroupsAsync(setup.ContainerId)).ToDictionary(group => group.Id);

            sources.Where(source => source.GroupId is not { } id || !groups.ContainsKey(id)).Select(Describe)
                .Should().BeEmpty($"every source the {profile.Key} profile sets up must be in a group; these are not");
            foreach (MarketplaceSite site in profile.Searches.Select(search => search.Site).Distinct())
            {
                var source = sources.Single(item => item.Family == MarketplaceProvisioner.FamilyOf(site) && item.Handle == site.Handle);
                groups[source.GroupId!.Value].Name.Should().Be(site.Group, site.Key);
            }
            groups.Values.Should().OnlyContain(group => group.ShortName == null, "a lone source's group displays its name");
        }
    }

    [Fact]
    public async Task Setup_puts_an_existing_ungrouped_source_in_its_group_and_never_replaces_a_group_it_has()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = Provisioner(registry);
        var setup = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));
        var olx = Value(await registry.ListSourcesAsync(setup.ContainerId)).Single(source => source.Handle == MarketplaceSite.Olx.Handle);
        var brand = Value(await registry.ListSourceGroupsAsync(setup.ContainerId)).Single(group => group.Name == MarketplaceSite.Olx.Group);

        Value(await registry.UpdateSourceAsync(olx.Id, new() { ClearGroup = true }));

        Value(await registry.GetSourceAsync(olx.Id)).GroupId.Should().BeNull();

        Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        Value(await registry.GetSourceAsync(olx.Id)).GroupId.Should().Be(brand.Id, "setup fills a null group");

        var operatorGroup = Value(await registry.DeclareSourceGroupAsync(new() { ContainerId = setup.ContainerId, Name = "Operator's own group" }));
        Value(await registry.UpdateSourceAsync(olx.Id, new() { GroupId = operatorGroup.Id }));
        Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        Value(await registry.GetSourceAsync(olx.Id)).GroupId.Should().Be(operatorGroup.Id, "setup never overwrites a group");
    }

    /// <summary>Lists the searches whose site declares no usable group, as <c>profile/search (site)</c>.</summary>
    private static string[] Ungrouped(IEnumerable<MarketplaceProfile> profiles) =>
    [
        .. profiles.SelectMany(profile => profile.Searches.Select(search => (profile, search)))
            .Where(entry => string.IsNullOrWhiteSpace(entry.search.Site.Group) || entry.search.Site.Group.Trim().Length > 200)
            .Select(entry => $"{entry.profile.Key}/{entry.search.Key} ({entry.search.Site.Key})"),
    ];

    private static string Describe(SourceModel source) => $"{source.Family}/{source.Handle}";

    private static MarketplaceProvisioner Provisioner(FakeRegistrationBroker registry) =>
        new(registry, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new MarketplaceListingFilter()]));

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
