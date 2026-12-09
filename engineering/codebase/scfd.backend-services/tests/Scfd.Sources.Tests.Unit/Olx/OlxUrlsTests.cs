using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace Scfd.Sources.Tests.Unit.Olx;

public sealed class OlxUrlsTests
{
    [Fact]
    public void Allows_ShouldAcceptEveryRouteOfTheExternalTree()
    {
        var reader = new OlxCaptureReader();
        var routes = OlxCategories.External.Select(category => category.Route).ToList();

        var refused = routes
            .Where(route => !reader.IsAllowed(new Uri(OlxConstants.WebsiteUrl, route)))
            .ToList();

        routes.Should().NotBeEmpty();
        refused.Should().BeEmpty($"the URL rules must allow every category route, yet refused {string.Join(", ", refused)}");
    }
}
