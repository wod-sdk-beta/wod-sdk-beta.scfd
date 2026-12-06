using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins a source's own tree beyond the generic rules: its base URL, unique native ids and routes, and the
/// lookups by native id and by route or URL.</summary>
public sealed class SourceCategoryTreeTests
{
    private static readonly SourceCategoryTree Tree = CategoryFixture.External();

    [Fact]
    public void TryFindByNativeId_ShouldFindTheNode_OrNothing()
    {
        Tree.TryFindByNativeId("5", out var sale).Should().BeTrue();
        sale!.Key.Should().Be("real-estate/apartments/sale");
        Tree.TryFindByNativeId("99", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/")]
    [InlineData("/nedvizhimost/kvartiry")]
    [InlineData("/nedvizhimost/kvartiry/?page=2")]
    [InlineData("https://www.olx.uz/nedvizhimost/kvartiry/")]
    [InlineData("https://olx.uz/nedvizhimost/kvartiry/?search%5Bfilter%5D=1#top")]
    public void TryFindByRoute_ShouldTakeAPathOrAnAbsoluteUrl(string route)
    {
        Tree.TryFindByRoute(route, out var node).Should().BeTrue();
        node!.Key.Should().Be("real-estate/apartments");
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/arenda/")]
    [InlineData("https://www.example.com/nedvizhimost/kvartiry/")]
    [InlineData("")]
    public void TryFindByRoute_ShouldFindNothing_ForAnUnknownRouteOrAnotherHost(string route)
    {
        Tree.TryFindByRoute(route, out _).Should().BeFalse();
    }

    [Fact]
    public void Load_ShouldThrow_WhenANativeIdRepeats()
    {
        var load = () => SourceCategoryTree.Load(CategoryFixture.BaseUrl,
            [CategoryFixture.Node("a", "1", "/a/"), CategoryFixture.Node("b", "1", "/b/")]);

        load.Should().Throw<ArgumentException>().WithMessage("*native id '1'*'b'*");
    }

    [Fact]
    public void Load_ShouldThrow_WhenARouteRepeats()
    {
        var load = () => SourceCategoryTree.Load(CategoryFixture.BaseUrl,
            [CategoryFixture.Node("a", "1", "/a/"), CategoryFixture.Node("b", "2", "/a")]);

        load.Should().Throw<ArgumentException>().WithMessage("*route '/a'*'b'*repeats*");
    }

    [Fact]
    public void Load_ShouldThrow_WhenTheBaseUrlIsRelative()
    {
        var load = () => SourceCategoryTree.Load(new Uri("/olx", UriKind.Relative),
            [CategoryFixture.Node("a", "1", "/a/")]);

        load.Should().Throw<ArgumentException>().WithMessage("*not absolute*");
    }
}
