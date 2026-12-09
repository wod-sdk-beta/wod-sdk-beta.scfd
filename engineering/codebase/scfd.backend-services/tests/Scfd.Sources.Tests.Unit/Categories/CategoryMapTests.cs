using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the map between a source's two trees: the lookups over the fixture. The rules a map spec must meet are the
/// validator's.</summary>
public sealed class CategoryMapTests
{
    private static readonly CategoryMap Map = CategoryFixture.Map();

    [Fact]
    public void InternalOf_ShouldFindTheNearestMerge_AndNothingAboveOrOutside()
    {
        Map.InternalOf("real-estate/apartments/sale")!.Key.Should().Be("real-estate/apartments");
        Map.InternalOf("real-estate/apartments")!.Key.Should().Be("real-estate/apartments");
        Map.InternalOf("real-estate").Should().BeNull();
        Map.InternalOf("jobs/drivers").Should().BeNull();

        var unknown = () => Map.InternalOf("real-estate/garages");

        unknown.Should().Throw<ArgumentException>().WithMessage("*lacks*'real-estate/garages'*");
    }

    [Fact]
    public void DealOf_ShouldTakeTheNodesOwnDeal_OrItsNearestAncestors()
    {
        Map.DealOf("real-estate/apartments/sale").Should().Be(CategoryDealType.Sale);
        Map.DealOf("real-estate/daily-rent/houses").Should().Be(CategoryDealType.Daily);
        Map.DealOf("real-estate/apartments").Should().BeNull();
        Map.DealOf("jobs").Should().BeNull();
    }

    [Fact]
    public void MembersOf_ShouldListTheMergedSubtrees_IncludingThoseOfInternalDescendants()
    {
        Map.MembersOf("real-estate/apartments").Select(node => node.Key).Should().Equal(
            "real-estate/apartments",
            "real-estate/apartments/long-term-rent",
            "real-estate/apartments/daily-rent",
            "real-estate/apartments/sale",
            "real-estate/apartments/exchange");
        Map.MembersOf("real-estate").Should().HaveCount(11).And.NotContain(node => node.Key.StartsWith("jobs"));
    }

    [Fact]
    public void DealsOf_ShouldListTheMembersDistinctDeals()
    {
        Map.DealsOf("real-estate/apartments").Should()
            .Equal(CategoryDealType.Rent, CategoryDealType.Daily, CategoryDealType.Sale, CategoryDealType.Exchange);
        Map.DealsOf("real-estate/land").Should().Equal(CategoryDealType.Rent, CategoryDealType.Sale);
        Map.DealsOf("real-estate/daily-rent").Should().Equal(CategoryDealType.Daily);
    }

    [Fact]
    public void RoutesFor_ShouldDescendOnlyWhereTheDealSplits_AndKeepTheFilteredDeals()
    {
        Map.RoutesFor("real-estate/apartments").Should().Equal(
            "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/",
            "/nedvizhimost/kvartiry/arenda-posutochno/",
            "/nedvizhimost/kvartiry/prodazha/",
            "/nedvizhimost/kvartiry/obmen/");
        Map.RoutesFor("real-estate/apartments", CategoryDealType.Rent, CategoryDealType.Daily).Should().Equal(
            "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/",
            "/nedvizhimost/kvartiry/arenda-posutochno/");
        Map.RoutesFor("real-estate/daily-rent").Should().Equal("/nedvizhimost/posutochno_pochasovo/");
        Map.RoutesFor("real-estate", CategoryDealType.Daily).Should().Equal(
            "/nedvizhimost/kvartiry/arenda-posutochno/",
            "/nedvizhimost/posutochno_pochasovo/");

        var unknown = () => Map.RoutesFor("jobs");

        unknown.Should().Throw<ArgumentException>().WithMessage("*internal tree lacks*'jobs'*");
    }

    [Fact]
    public void RoutesFor_ShouldKeepAMergeWithNoDeal_OnlyWithoutAFilter()
    {
        var map = Build(internalNodes: [CategoryFixture.Internal("land", "real-estate/land"),
            CategoryFixture.Internal("apartments", "real-estate/apartments"),
            CategoryFixture.Internal("daily", "real-estate/daily-rent")], deals: new Dictionary<string, CategoryDealType>());

        map.RoutesFor("land").Should().Equal("/nedvizhimost/zemlja/");
        map.RoutesFor("land", CategoryDealType.Sale).Should().BeEmpty();
        map.DealsOf("land").Should().BeEmpty();
    }

    [Fact]
    public void Build_ShouldRefuseANullSpec()
    {
        var build = () => CategoryMap.Build(null!, CategoryFixture.SourceUrl);

        build.Should().Throw<ArgumentNullException>();
    }

    private static CategoryMap Build(
        IReadOnlyList<InternalCategorySpec>? internalNodes = null,
        IReadOnlyDictionary<string, CategoryDealType>? deals = null,
        IReadOnlyList<string>? excluded = null)
    {
        var spec = CategoryFixture.MapSpec() with
        {
            InternalCategories = internalNodes ?? CategoryFixture.InternalNodes(),
            Deals = deals ?? CategoryFixture.Deals(),
            Excluded = excluded ?? CategoryFixture.Excluded(),
        };

        return CategoryMap.Build(spec, CategoryFixture.SourceUrl);
    }
}
