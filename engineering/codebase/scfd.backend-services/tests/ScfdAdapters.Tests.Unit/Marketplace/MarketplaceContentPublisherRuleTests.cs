using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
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
    public async Task Setup_puts_every_site_source_in_a_publisher_named_after_its_brand()
    {
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            var registry = new FakeRegistrationBroker();
            var setup = Value(await Provisioner(registry).EnsureAsync(profile));

            var sources = Value(await registry.ListContentSourcesAsync());
            var publishers = Value(await registry.ListContentPublishersAsync()).ToDictionary(publisher => publisher.Id);

            sources.Where(source => !publishers.ContainsKey(source.ContentPublisherId)).Select(Describe)
                .Should().BeEmpty($"every source the {profile.Key} profile sets up must be in a publisher; these are not");
            foreach (MarketplaceSite site in profile.Searches.Select(search => search.Site).Distinct())
            {
                var source = MarketplaceProvisioner.FindContentSource(sources, site)!;
                publishers[source.ContentPublisherId].Name.Should().Be(site.ContentPublisher, site.Key);
                publishers[source.ContentPublisherId].Key.Should().Be(site.Key);
            }
        }
    }

    /// <summary>Lists the searches whose site declares no usable publisher, as <c>profile/search (site)</c>.</summary>
    private static string[] WithoutPublisher(IEnumerable<MarketplaceProfile> profiles) =>
    [
        .. profiles.SelectMany(profile => profile.Searches.Select(search => (profile, search)))
            .Where(entry => string.IsNullOrWhiteSpace(entry.search.Site.ContentPublisher) || entry.search.Site.ContentPublisher.Trim().Length > 200)
            .Select(entry => $"{entry.profile.Key}/{entry.search.Key} ({entry.search.Site.Key})"),
    ];

    private static string Describe(ContentSourceModel source) => $"{source.PlatformInstanceType}/{source.Url}";

    private static MarketplaceProvisioner Provisioner(FakeRegistrationBroker registry) =>
        new(registry, new FakeContentSourceDeclarations(registry), new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new MarketplaceListingFilter()]), registered: EverySource.Marketplace);

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
