using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ContentPublishers;

namespace ScfdAdapters.Tests.Unit.Declarations;

public sealed class OlxContentPackageTests
{
    private static readonly MarketplaceSite Site = MarketplaceSite.Olx;

    [Fact]
    public void Declaration_ShouldDeclareOlxUz()
    {
        var declaration = OlxContentPackage.Declaration;

        declaration.Organizations.Should().ContainSingle().Which.Key.Value.Should().Be("olx_uz");
        declaration.Brands.Should().ContainSingle().Which.Should().Match<BrandSpec>(brand => brand.OrganizationKey.Value == "olx_uz");
        declaration.ContentPublishers.Should().ContainSingle().Which.Key.Value.Should().Be("olx_uz");

        var source = declaration.ContentSources.Should().ContainSingle().Which;
        source.Key.Value.Should().Be("olx_uz_website");
        source.ContentPublisherKey.Value.Should().Be("olx_uz");
        source.Name.Should().Be("OLX");
        source.PlatformInstanceType.Should().Be(PlatformInstanceType.Other);
        source.Url.AbsoluteUri.Should().Be("https://www.olx.uz/");
        source.ReadMethod.Should().Be(ContentSourceReadMethod.Page);
    }

    /// <summary>Pins the declared values to what the provisioner builds today.</summary>
    [Fact]
    public void Declaration_ShouldEqualWhatTheMarketplaceProvisionerBuildsToday()
    {
        var declaration = OlxContentPackage.Declaration;
        var publisher = declaration.ContentPublishers.Single();

        declaration.ContentSources.Single().Should().Be(MarketplaceProvisioner.SpecOf(Site));
        publisher.Key.Value.Should().Be(Site.Key);
        publisher.Name.Should().Be(Site.ContentPublisher);
        publisher.Description.Should().Be(Site.Description);
        publisher.Logo.ContentType.Should().Be(ContentPublisherLogoResources.Load(Site.Key).ContentType);
        publisher.Logo.Content.ToArray().Should().Equal(ContentPublisherLogoResources.Load(Site.Key).Content.ToArray());
    }
}
