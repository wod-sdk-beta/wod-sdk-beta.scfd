using System.Xml.Linq;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Validators;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.PostPublishers;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace ScfdAdapters.Tests.Unit.PostPublishers;

public sealed class PostPublisherLogoResourcesTests
{
    private readonly IValidator<PostPublisherSpec> validator =
        new FluentValidationAdapter<PostPublisherSpec>([new PostPublisherSpecValidator()]);

    [Fact]
    public void Registries_ShouldBundleAnSvgForEveryPublisher()
    {
        var publishers = OcharoPostSourceRegistry.Current.PostPublishers
            .Select(publisher => (Key: publisher.Id, Name: publisher.Name, publisher.Description))
            .Concat(MarketplaceProfiles.All.SelectMany(profile => profile.Searches)
                .Select(search => (search.Site.Key, Name: search.Site.PostPublisher, search.Site.Description)))
            .DistinctBy(publisher => publisher.Key, StringComparer.Ordinal);
        var svg = XName.Get("svg", "http://www.w3.org/2000/svg");

        foreach (var (key, name, description) in publishers)
        {
            var logo = PostPublisherLogoResources.Load(key);
            var spec = new PostPublisherSpec { Key = key, Name = name, Description = description, Logo = logo };
            validator.Validate(spec).Should().BeNull($"publisher '{key}' supplies a valid specification");

            using var stream = new MemoryStream(logo.Content.ToArray());
            var document = XDocument.Load(stream);
            document.Root?.Name.Should().Be(svg, $"publisher '{key}' supplies an SVG document");
        }
    }
}
