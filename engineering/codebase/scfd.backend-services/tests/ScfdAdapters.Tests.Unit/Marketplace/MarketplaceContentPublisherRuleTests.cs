using AwesomeAssertions;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Unit.Marketplace;

/// <summary>The rule "every source belongs to a publisher" for the sources a marketplace profile sets up.</summary>
public sealed class MarketplaceContentPublisherRuleTests
{
    [Fact]
    public void Every_search_of_every_profile_is_on_a_site_that_declares_a_publisher()
    {
        MarketplaceProfiles.All.Should().NotBeEmpty();

        WithoutPublisher(MarketplaceProfiles.All).Should().BeEmpty("every marketplace source must declare a publisher; these declare none");
    }

    [Fact]
    public void The_check_names_the_source_that_declares_no_publisher()
    {
        var profile = MarketplaceProfiles.Haven with
        {
            Searches = [.. MarketplaceProfiles.Haven.Searches.Select(search => search.Site == MarketplaceSite.Joymee
                ? search with { Site = MarketplaceSite.Joymee with { ContentPublisher = " " } } : search)],
        };

        WithoutPublisher([profile]).Should().Equal("haven/joymee-apartments-rent (joymee_uz)");
    }

    [Fact]
    public void Every_site_source_spec_is_keyed_under_a_publisher_named_after_its_site()
    {
        foreach (MarketplaceSite site in MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site).Distinct())
        {
            var spec = MarketplaceProvisioner.SpecOf(site);

            spec.ContentPublisherKey.Value.Should().Be(site.Key);
            spec.Key.Value.Should().Be($"{site.Key}_{site.SourceKeySuffix}");
        }
    }

    /// <summary>Lists the searches whose site declares no usable publisher, as <c>profile/search (site)</c>.</summary>
    private static string[] WithoutPublisher(IEnumerable<MarketplaceProfile> profiles) =>
    [
        .. profiles.SelectMany(profile => profile.Searches.Select(search => (profile, search)))
            .Where(entry => string.IsNullOrWhiteSpace(entry.search.Site.ContentPublisher) || entry.search.Site.ContentPublisher.Trim().Length > 200)
            .Select(entry => $"{entry.profile.Key}/{entry.search.Key} ({entry.search.Site.Key})"),
    ];
}
