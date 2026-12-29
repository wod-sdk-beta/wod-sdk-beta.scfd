using System.Xml.Linq;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPublishers;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.ContentPublishers;

public sealed class ContentPublisherLogoResourcesTests
{
    [Fact]
    public void Registries_ShouldBundleAnSvgForEveryPublisher()
    {
        var publishers = OcharoContentSourceRegistry.Current.ContentPublishers
            .Select(publisher => (Key: publisher.Id, Name: publisher.Name, publisher.Description))
            .Concat(MarketplaceProfiles.All.SelectMany(profile => profile.Searches)
                .Select(search => (search.Site.Key, Name: search.Site.ContentPublisher, search.Site.Description)))
            .DistinctBy(publisher => publisher.Key, StringComparer.Ordinal);
        var svg = XName.Get("svg", "http://www.w3.org/2000/svg");

        foreach (var (key, name, description) in publishers)
        {
            var logo = Logo(key);
            var spec = new ContentPublisherSpec { Key = new OrganizationKey(key), Name = name, Description = description, Logo = logo };
            ContentPublisherSpecChecks.SpecValid(spec).Should().BeEmpty($"publisher '{key}' supplies a valid specification");

            using var stream = new MemoryStream(logo.Content.ToArray());
            var document = XDocument.Load(stream);
            (document.Root?.Name).Should().Be(svg, $"publisher '{key}' supplies an SVG document");
        }
    }

    [Fact]
    public void ShippedModule_ShouldCarryNoPublisherLogo()
    {
        typeof(OcharoContentSourceRegistry).Assembly.GetManifestResourceNames()
            .Should().NotContain(name => name.EndsWith(".svg", StringComparison.Ordinal));
    }

    /// <summary>A package's publisher carries its own logo; this project embeds every other publisher's artwork.</summary>
    private static FileContentSpec Logo(string key)
    {
        var packaged = new[] { AfishaContentPackage.Declaration, OlxContentPackage.Declaration }
            .SelectMany(package => package.ContentPublishers)
            .SingleOrDefault(publisher => publisher.Key.Value == key);

        if (packaged is not null)
            return packaged.Logo;

        using var stream = typeof(ContentPublisherLogoResourcesTests).Assembly.GetManifestResourceStream($"PublisherLogos.{key}.svg")
            ?? throw new InvalidOperationException($"The logo resource for publisher '{key}' is missing.");
        var content = new byte[stream.Length];
        stream.ReadExactly(content);

        return new FileContentSpec { ContentType = ContentPublisherConstants.LogoContentType, Content = content };
    }
}
