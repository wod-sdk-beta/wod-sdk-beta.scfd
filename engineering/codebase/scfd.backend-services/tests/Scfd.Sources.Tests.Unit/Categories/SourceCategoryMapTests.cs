using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the map between a source's two trees: the lookups over the fixture, and every rule that fails a
/// load.</summary>
public sealed class SourceCategoryMapTests
{
    private static readonly SourceCategoryMap Map = CategoryFixture.Map();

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
        Map.DealOf("real-estate/apartments/sale").Should().Be(SourceDeal.Sale);
        Map.DealOf("real-estate/daily-rent/houses").Should().Be(SourceDeal.Daily);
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
            .Equal(SourceDeal.Rent, SourceDeal.Daily, SourceDeal.Sale, SourceDeal.Exchange);
        Map.DealsOf("real-estate/land").Should().Equal(SourceDeal.Rent, SourceDeal.Sale);
        Map.DealsOf("real-estate/daily-rent").Should().Equal(SourceDeal.Daily);
    }

    [Fact]
    public void RoutesFor_ShouldDescendOnlyWhereTheDealSplits_AndKeepTheFilteredDeals()
    {
        Map.RoutesFor("real-estate/apartments").Should().Equal(
            "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/",
            "/nedvizhimost/kvartiry/arenda-posutochno/",
            "/nedvizhimost/kvartiry/prodazha/",
            "/nedvizhimost/kvartiry/obmen/");
        Map.RoutesFor("real-estate/apartments", SourceDeal.Rent, SourceDeal.Daily).Should().Equal(
            "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/",
            "/nedvizhimost/kvartiry/arenda-posutochno/");
        Map.RoutesFor("real-estate/daily-rent").Should().Equal("/nedvizhimost/posutochno_pochasovo/");
        Map.RoutesFor("real-estate", SourceDeal.Daily).Should().Equal(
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
            CategoryFixture.Internal("daily", "real-estate/daily-rent")], deals: []);

        map.RoutesFor("land").Should().Equal("/nedvizhimost/zemlja/");
        map.RoutesFor("land", SourceDeal.Sale).Should().BeEmpty();
        map.DealsOf("land").Should().BeEmpty();
    }

    public static TheoryData<string, string> Failures()
    {
        return new TheoryData<string, string>
        {
            { "unknown merge", "*'real-estate/garages'*external tree lacks*" },
            { "merged twice", "*'real-estate/land' is merged twice*" },
            { "merge under merge", "*merge 'real-estate/apartments/sale'*under the merge 'real-estate/apartments'*" },
            { "unknown deal", "*deal of 'real-estate/garages'*lacks*" },
            { "deal twice", "*'real-estate/land/sale' has a deal twice*" },
            { "deal under deal", "*deal of 'real-estate/daily-rent/houses'*under the deal of 'real-estate/daily-rent'*" },
            { "unknown exclusion", "*exclusion 'real-estate/garages'*lacks*" },
            { "merge under exclusion", "*merge 'real-estate/land'*excluded category 'real-estate/land'*" },
            { "exclusion under merge", "*excluded category 'real-estate/land/rent'*under the merge 'real-estate/land'*" },
            { "uncovered leaf", "*leaf 'jobs/drivers'*neither merged nor excluded*" },
        };
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void Build_ShouldFailTheLoad(string failure, string message)
    {
        var internalNodes = CategoryFixture.InternalNodes().ToList();
        var deals = CategoryFixture.Deals().ToList();
        var excluded = CategoryFixture.Excluded().ToList();

        switch (failure)
        {
            case "unknown merge":
                internalNodes.Add(CategoryFixture.Internal("garages", "real-estate/garages"));
                break;
            case "merged twice":
                internalNodes.Add(CategoryFixture.Internal("land", "real-estate/land"));
                break;
            case "merge under merge":
                internalNodes.Add(CategoryFixture.Internal("apartment-sales", "real-estate/apartments/sale"));
                break;
            case "unknown deal":
                deals.Add(new KeyValuePair<string, SourceDeal>("real-estate/garages", SourceDeal.Rent));
                break;
            case "deal twice":
                deals.Add(new KeyValuePair<string, SourceDeal>("real-estate/land/sale", SourceDeal.Sale));
                break;
            case "deal under deal":
                deals.Add(new KeyValuePair<string, SourceDeal>("real-estate/daily-rent/houses", SourceDeal.Daily));
                break;
            case "unknown exclusion":
                excluded.Add("real-estate/garages");
                break;
            case "merge under exclusion":
                excluded.Add("real-estate/land");
                break;
            case "exclusion under merge":
                excluded.Add("real-estate/land/rent");
                break;
            case "uncovered leaf":
                excluded.Clear();
                break;
        }

        var build = () => Build(internalNodes, deals, excluded);

        build.Should().Throw<ArgumentException>().WithMessage(message);
    }

    private static SourceCategoryMap Build(
        IEnumerable<InternalCategoryNode>? internalNodes = null,
        IEnumerable<KeyValuePair<string, SourceDeal>>? deals = null,
        IEnumerable<string>? excluded = null)
    {
        return SourceCategoryMap.Build(
            CategoryFixture.External(),
            CategoryTree<InternalCategoryNode>.Load(internalNodes ?? CategoryFixture.InternalNodes()),
            deals ?? CategoryFixture.Deals(),
            excluded ?? CategoryFixture.Excluded());
    }
}
