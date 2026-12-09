using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins a source's own tree beyond the generic lookups: its post source key and source URL, and the lookups by
/// native id and by route or URL.</summary>
public sealed class ExternalCategoryTreeTests
{
    private static readonly ExternalCategoryTree Tree = CategoryFixture.External();

    [Fact]
    public void Load_ShouldKeepThePostSourceKeyAndTheSourceUrl()
    {
        Tree.PostSourceKey.Should().Be(CategoryFixture.Source);
        Tree.SourceUrl.Should().Be(CategoryFixture.SourceUrl);
    }

    [Fact]
    public void Load_ShouldRefuseANullSpec_AndANullSourceUrl()
    {
        var noSpec = () => ExternalCategoryTree.Load(null!, CategoryFixture.SourceUrl);
        var noUrl = () => ExternalCategoryTree.Load(CategoryFixture.ExternalSpec(), null!);

        noSpec.Should().Throw<ArgumentNullException>();
        noUrl.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Load_ShouldRefuseARelativeSourceUrl()
    {
        var load = () => ExternalCategoryTree.Load(CategoryFixture.ExternalSpec(), new Uri("/olx", UriKind.Relative));

        load.Should().Throw<ArgumentException>().WithParameterName("sourceUrl");
    }

    [Fact]
    public void TryFindByRoute_ShouldMatchTheHostOfTheSourceUrl()
    {
        var tree = ExternalCategoryTree.Load(CategoryFixture.ExternalSpec(), new Uri("https://www.example.com/"));

        tree.TryFindByRoute("https://example.com/nedvizhimost/kvartiry/", out var node).Should().BeTrue();
        node!.Key.Should().Be("real-estate/apartments");
        tree.TryFindByRoute("https://www.olx.uz/nedvizhimost/kvartiry/", out _).Should().BeFalse();
        tree.TryFindByRoute("/nedvizhimost/kvartiry/", out _).Should().BeTrue();
    }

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
}
