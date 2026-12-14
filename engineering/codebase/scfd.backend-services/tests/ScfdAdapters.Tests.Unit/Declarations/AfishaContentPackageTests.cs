using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ContentPublishers;

namespace ScfdAdapters.Tests.Unit.Declarations;

public sealed class AfishaContentPackageTests
{
    [Fact]
    public void Declaration_ShouldDeclareAfishaWithOneWebsiteSource()
    {
        var declaration = AfishaContentPackage.Declaration;

        declaration.Organizations.Should().ContainSingle().Which.Key.Value.Should().Be("afisha");
        declaration.Brands.Should().ContainSingle().Which.OrganizationKey.Value.Should().Be("afisha");
        declaration.ContentPublishers.Should().ContainSingle().Which.Key.Value.Should().Be("afisha");

        var source = declaration.ContentSources.Should().ContainSingle().Which;
        source.Key.Value.Should().Be("afisha_website");
        source.ContentPublisherKey.Value.Should().Be("afisha");
        source.Name.Should().Be("Afisha");
        source.PlatformInstanceType.Should().Be(PlatformInstanceType.Other);
        source.Url.AbsoluteUri.Should().Be("https://www.afisha.uz/");
        source.ReadMethod.Should().Be(ContentSourceReadMethod.Page);
    }

    /// <summary>Pins the declared values to today's registry, bar the one source's key and URL.</summary>
    [Fact]
    public void Declaration_ShouldEqualWhatTheOcharoRegistryBuildsToday_BarTheSourceKeyAndUrl()
    {
        var declaration = AfishaContentPackage.Declaration;
        var publisher = OcharoContentSourceRegistry.Current.ContentPublishers.Single(item => item.Id == "afisha");
        var declared = declaration.ContentPublishers.Single();

        declared.Name.Should().Be(publisher.Name);
        declared.Description.Should().Be(publisher.Description);
        declared.Logo.ContentType.Should().Be(ContentPublisherLogoResources.Load("afisha").ContentType);
        declared.Logo.Content.ToArray().Should().Equal(ContentPublisherLogoResources.Load("afisha").Content.ToArray());

        var routes = OcharoContentSourceRegistry.Current.Routes(includeInstagram: false, new HashSet<string> { "afisha" }).ToArray();
        routes.Should().NotBeEmpty();

        foreach (var route in routes)
        {
            var today = OcharoContentSourceProvisioner.SpecOf(route)!;
            declaration.ContentSources.Single().Should().Be(today with { Key = declaration.ContentSources.Single().Key, Url = declaration.ContentSources.Single().Url });
        }
    }
}
