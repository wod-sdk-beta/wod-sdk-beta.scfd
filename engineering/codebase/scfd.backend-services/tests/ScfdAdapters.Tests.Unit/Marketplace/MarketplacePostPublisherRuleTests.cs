using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Marketplace;

namespace ScfdAdapters.Tests.Unit.Marketplace;

/// <summary>The rule "every source belongs to a publisher, even a lone one", for the sources a marketplace profile sets up
/// (<c>engineering/development/source-catalog.md</c> § Every source has a publisher): each site declares a publisher named after its
/// publisher brand, and setup puts the site's source in it. A site-less source registered by hand is outside the rule.</summary>
public sealed class MarketplacePostPublisherRuleTests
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
                ? search with { Site = MarketplaceSite.Joymee with { PostPublisher = " " } } : search)],
        };

        WithoutPublisher([profile]).Should().Equal("haven/joymee-apartments-rent (joymee-uz)");
    }

    [Fact]
    public async Task Setup_puts_every_site_source_in_a_publisher_named_after_its_brand()
    {
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            var registry = new FakeRegistrationBroker();
            var setup = Value(await Provisioner(registry).EnsureAsync(profile));

            var sources = Value(await registry.ListPostSourcesAsync());
            var publishers = Value(await registry.ListPostPublishersAsync()).ToDictionary(publisher => publisher.Id);

            sources.Where(source => source.PostPublisherId is not { } id || !publishers.ContainsKey(id)).Select(Describe)
                .Should().BeEmpty($"every source the {profile.Key} profile sets up must be in a publisher; these are not");
            foreach (MarketplaceSite site in profile.Searches.Select(search => search.Site).Distinct())
            {
                var source = sources.Single(item => item.Family == MarketplaceProvisioner.FamilyOf(site) && item.Handle == site.Handle);
                publishers[source.PostPublisherId!.Value].Name.Should().Be(site.PostPublisher, site.Key);
                publishers[source.PostPublisherId!.Value].Key.Should().Be(site.Key);
            }
        }
    }

    [Fact]
    public async Task Setup_files_an_existing_source_under_its_publisher_and_never_replaces_one_it_has()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = Provisioner(registry);
        var setup = Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));
        var olx = Value(await registry.ListPostSourcesAsync()).Single(source => source.Handle == MarketplaceSite.Olx.Handle);
        var brand = Value(await registry.ListPostPublishersAsync()).Single(publisher => publisher.Name == MarketplaceSite.Olx.PostPublisher);

        Value(await registry.UpdatePostSourceAsync(olx.Id, new() { ClearPostPublisher = true }));

        Value(await registry.GetPostSourceAsync(olx.Id)).PostPublisherId.Should().BeNull();

        Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        Value(await registry.GetPostSourceAsync(olx.Id)).PostPublisherId.Should().Be(brand.Id, "setup fills a null publisher");

        var operatorPublisher = Value(await registry.DeclarePostPublisherAsync(new() { Name = "Operator's own publisher" }));
        Value(await registry.UpdatePostSourceAsync(olx.Id, new() { PostPublisherId = operatorPublisher.Id }));
        Value(await provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        Value(await registry.GetPostSourceAsync(olx.Id)).PostPublisherId.Should().Be(operatorPublisher.Id, "setup never overwrites a publisher");
    }

    /// <summary>Lists the searches whose site declares no usable publisher, as <c>profile/search (site)</c>.</summary>
    private static string[] WithoutPublisher(IEnumerable<MarketplaceProfile> profiles) =>
    [
        .. profiles.SelectMany(profile => profile.Searches.Select(search => (profile, search)))
            .Where(entry => string.IsNullOrWhiteSpace(entry.search.Site.PostPublisher) || entry.search.Site.PostPublisher.Trim().Length > 200)
            .Select(entry => $"{entry.profile.Key}/{entry.search.Key} ({entry.search.Site.Key})"),
    ];

    private static string Describe(PostSourceModel source) => $"{source.Family}/{source.Handle}";

    private static MarketplaceProvisioner Provisioner(FakeRegistrationBroker registry) =>
        new(registry, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new MarketplaceListingFilter()]));

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
