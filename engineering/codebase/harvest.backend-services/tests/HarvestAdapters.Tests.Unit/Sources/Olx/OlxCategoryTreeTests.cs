using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Olx;

namespace HarvestAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins the OLX category data file the adapter embeds: it loads as one whole tree of OLX.uz's 917 categories
/// keyed by English paths, so a bad edit to the file fails here rather than in a run.</summary>
public sealed partial class OlxCategoryTreeTests
{
    private static readonly SourceCategoryTree Tree = new OlxSourceAdapter().Categories(Source());

    [Fact]
    public void Categories_ShouldLoadTheDataFile_WithEveryNodeNamedInUzbekAndRussian()
    {
        Tree.BaseUrl.Should().Be(new Uri("https://www.olx.uz/"));
        Tree.Nodes.Should().HaveCount(917);
        Tree.Top.Should().HaveCount(12).And.OnlyContain(node => node.Depth == 1);
        Tree.Nodes.Count(node => node.Depth == 1).Should().Be(12);
        Tree.Nodes.Should().OnlyContain(node => node.Labels.Count == 2
            && !string.IsNullOrWhiteSpace(node.Labels["uz"]) && !string.IsNullOrWhiteSpace(node.Labels["ru"]));
        Tree.Nodes.Should().OnlyContain(node => node.TaxonomyKey == null, "no category is mapped yet");
    }

    [Fact]
    public void Categories_ShouldKeyApartmentsInEnglish_WithOlxCodesOnlyInRouteAndNativeId()
    {
        Tree.TryFind("real-estate/apartments", out var apartments).Should().BeTrue();
        apartments!.Route.Should().Be("/nedvizhimost/kvartiry/");
        apartments.NativeId.Should().Be("1511");
        apartments.ParentKey.Should().Be("real-estate");
        Tree.TryFind("nedvizhimost/kvartiry", out _).Should().BeFalse();
    }

    [Fact]
    public void Categories_ShouldKeyEveryNodeInLowercaseEnglishKebabCase()
    {
        Tree.Nodes.Select(node => node.Key).Where(key => !KeyForm().IsMatch(key)).Should().BeEmpty();
    }

    [Fact]
    public void Categories_ShouldHoldUniqueKeysNativeIdsAndRoutes()
    {
        Tree.Nodes.Select(node => node.Key).Should().OnlyHaveUniqueItems();
        Tree.Nodes.Select(node => node.NativeId).Should().OnlyHaveUniqueItems();
        Tree.Nodes.Select(node => node.Route).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Categories_ShouldHoldEveryParent()
    {
        var keys = Tree.Nodes.Select(node => node.Key).ToHashSet(StringComparer.Ordinal);

        Tree.Nodes.Where(node => node.ParentKey != null).Select(node => node.ParentKey!).Should().BeSubsetOf(keys);
    }

    [Fact]
    public void ChildrenOf_Apartments_ShouldListLongTermRentSaleAndExchange_InOlxOrder()
    {
        Tree.ChildrenOf("real-estate/apartments").Select(node => node.Route).Should().Equal(
            "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", "/nedvizhimost/kvartiry/prodazha/",
            "/nedvizhimost/kvartiry/obmen/");
    }

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyForm();

    private static SourceModel Source() => new()
    {
        Id = Guid.NewGuid(), ContainerId = Guid.NewGuid(), Family = SourceFamily.Site, Handle = "www.olx.uz",
        Coverage = SourceCoverage.Filtered, Completeness = SourceCompleteness.Window, Posture = SourcePosture.OwnFetch,
        Permission = SourcePermission.Open, PoolShareable = false, RobotsPolicy = RobotsPolicy.Obey,
        ConsentBasis = default, Authority = 50, RetentionClass = "standard", CapabilityPolicy = new(),
        State = SourceState.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
