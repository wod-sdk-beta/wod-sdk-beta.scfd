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
        var tree = OlxCategoryTrees.External;

        var refused = tree.Nodes
            .Where(node => !reader.IsAllowed(new Uri(OlxConstants.WebsiteUrl, node.Route)))
            .Select(node => node.Route)
            .ToList();

        tree.Nodes.Should().NotBeEmpty();
        refused.Should().BeEmpty($"the URL rules must allow every category route, yet refused {string.Join(", ", refused)}");
    }
}
