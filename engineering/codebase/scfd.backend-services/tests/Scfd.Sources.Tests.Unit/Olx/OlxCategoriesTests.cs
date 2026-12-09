using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace Scfd.Sources.Tests.Unit.Olx;

/// <summary>Pins OLX.uz's declared categories: a registry checks its real declaration data, so
/// <see cref="OlxCategories.Current"/> trusts it.</summary>
public sealed class OlxCategoriesTests
{
    private static readonly PostSourceCategories<OlxExternalCategoryType, OlxInternalCategoryType> Categories = OlxCategories.Current;

    private static readonly IReadOnlyList<OlxInternalCategoryType> Leaves = OlxCategories.Internal
        .Select(category => category.Category)
        .Where(category => Categories.ChildrenOf(category).Count == 0)
        .ToList();

    [Fact]
    public void External_ShouldDeclareEveryMemberOnce_EachWithOneUniqueRoute()
    {
        var declared = OlxCategories.External.Select(category => category.Category).ToList();

        declared.Should().HaveCount(917).And.OnlyHaveUniqueItems();
        declared.Should().BeEquivalentTo(Enum.GetValues<OlxExternalCategoryType>());
        OlxCategories.External.Select(category => category.Route).Should().OnlyHaveUniqueItems();
        OlxCategories.External.Should().OnlyContain(category => category.Route.StartsWith('/') && category.Route.EndsWith('/'));
        OlxCategories.External.Select(category => CategoryRoute.RelativePathOf(category.Route)).Should().OnlyContain(path => path != null)
            .And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void External_ShouldKeepOlxsOrder_FromTheTopCategories()
    {
        OlxCategories.External[0].Should().Be(new ExternalCategory<OlxExternalCategoryType>(OlxExternalCategoryType.Electronics, "/elektronika/"));
        OlxCategories.External.Single(category => category.Category == OlxExternalCategoryType.RealEstateApartments).Route
            .Should().Be("/nedvizhimost/kvartiry/");
    }

    [Fact]
    public void Internal_ShouldDeclareEveryMemberOnce_ByTheMembersOfTheEnum()
    {
        var declared = OlxCategories.Internal.Select(category => category.Category).ToList();

        declared.Should().HaveCount(89).And.OnlyHaveUniqueItems();
        declared.Should().BeEquivalentTo(Enum.GetValues<OlxInternalCategoryType>());
    }

    [Fact]
    public void Internal_ShouldHoldTwelveVerticalsWithNoParent_AndEveryOtherNodeUnderADeclaredParent()
    {
        var declared = OlxCategories.Internal.Select(category => category.Category).ToHashSet();
        var verticals = OlxCategories.Internal.Where(category => category.Parent is null).Select(category => category.Category).ToList();

        verticals.Should().Equal(
            OlxInternalCategoryType.RealEstate, OlxInternalCategoryType.Transport, OlxInternalCategoryType.Electronics, OlxInternalCategoryType.HomeGarden,
            OlxInternalCategoryType.Fashion, OlxInternalCategoryType.Kids, OlxInternalCategoryType.Animals, OlxInternalCategoryType.HobbiesSport,
            OlxInternalCategoryType.Services, OlxInternalCategoryType.Business, OlxInternalCategoryType.Jobs, OlxInternalCategoryType.Other);
        OlxCategories.Internal.Where(category => category.Parent is not null)
            .Select(category => category.Parent!.Value).Should().BeSubsetOf(declared);
    }

    [Fact]
    public void Internal_ShouldFormATree_WhereEveryNodeReachesAVerticalAndNoNodeIsItsOwnAncestor()
    {
        foreach (var category in OlxCategories.Internal.Select(row => row.Category))
        {
            var seen = new HashSet<OlxInternalCategoryType> { category };
            var node = category;

            while (Categories.ParentOf(node) is { } parent)
            {
                Categories.ChildrenOf(parent).Should().Contain(node);
                seen.Add(parent).Should().BeTrue($"{category} must not be its own ancestor");
                node = parent;
            }

            OlxCategories.Internal.Single(row => row.Category == node).Parent.Should().BeNull();
        }
    }

    [Fact]
    public void Internal_ShouldHoldAnApartmentsDealAsAChild()
    {
        Categories.ParentOf(OlxInternalCategoryType.RealEstateApartmentsRental).Should().Be(OlxInternalCategoryType.RealEstateApartments);
        Categories.ChildrenOf(OlxInternalCategoryType.RealEstateApartments).Should().Equal(
            OlxInternalCategoryType.RealEstateApartmentsRental, OlxInternalCategoryType.RealEstateApartmentsSale,
            OlxInternalCategoryType.RealEstateApartmentsExchange, OlxInternalCategoryType.RealEstateApartmentsDailyRental);
    }

    [Fact]
    public void Map_ShouldGiveEveryInternalLeafOneOrMoreOlxCategories_AndNoParentAny()
    {
        Leaves.Should().HaveCount(OlxCategories.Map.Count);
        OlxCategories.Map.Keys.Should().BeEquivalentTo(Leaves);
        OlxCategories.Map.Values.Should().OnlyContain(mapped => mapped.Count > 0);
        OlxCategories.Map.Values.Should().OnlyContain(mapped => mapped.Distinct().Count() == mapped.Count);
    }

    [Fact]
    public void Map_ShouldMapEachOlxCategoryAtMostOnce_AndNoneUnderAnotherMappedOne()
    {
        var mapped = OlxCategories.Map.Values.SelectMany(members => members).ToList();

        mapped.Should().OnlyHaveUniqueItems();

        var routeOf = OlxCategories.External.ToDictionary(category => category.Category, category => PathOf(category.Route));
        var mappedPaths = mapped.Select(member => routeOf[member]).ToHashSet(StringComparer.Ordinal);
        var underAnother = mapped.Where(member => Ancestors(routeOf[member]).Any(mappedPaths.Contains)).ToList();

        underAnother.Should().BeEmpty("a mapped category covers its whole route subtree");
    }

    [Fact]
    public void Map_ShouldCoverEveryOlxLeafExactlyOnce_ByAMappedCategoryAtOrAboveItOnItsRoutePath()
    {
        var paths = OlxCategories.External.Select(category => PathOf(category.Route)).ToHashSet(StringComparer.Ordinal);
        var parents = paths.SelectMany(Ancestors).Where(paths.Contains).ToHashSet(StringComparer.Ordinal);
        var mappedPaths = OlxCategories.Map.Values.SelectMany(members => members)
            .Select(member => PathOf(Categories.RouteOf(member))).ToHashSet(StringComparer.Ordinal);

        var leaves = OlxCategories.External.Where(category => !parents.Contains(PathOf(category.Route))).ToList();
        var miscovered = leaves
            .Select(leaf => (leaf.Category, Covers: mappedPaths.Count(mapped => IsAtOrAbove(mapped, PathOf(leaf.Route)))))
            .Where(leaf => leaf.Covers != 1)
            .ToList();

        leaves.Should().NotBeEmpty();
        miscovered.Should().BeEmpty("every OLX leaf is covered by exactly one mapped category");
    }

    [Fact]
    public void RoutesFor_ApartmentsShouldBeTheRoutesOfLongTermRentSaleExchangeAndDailyRentApartments()
    {
        Categories.ExternalsOf(OlxInternalCategoryType.RealEstateApartments).Should().Equal(
            OlxExternalCategoryType.RealEstateApartmentsLongTermRent, OlxExternalCategoryType.RealEstateApartmentsSale,
            OlxExternalCategoryType.RealEstateApartmentsExchange, OlxExternalCategoryType.RealEstateDailyRentApartments);
        Categories.RoutesFor(OlxInternalCategoryType.RealEstateApartments).Should().HaveCount(4).And.Equal(
            Categories.RouteOf(OlxExternalCategoryType.RealEstateApartmentsLongTermRent), Categories.RouteOf(OlxExternalCategoryType.RealEstateApartmentsSale),
            Categories.RouteOf(OlxExternalCategoryType.RealEstateApartmentsExchange), Categories.RouteOf(OlxExternalCategoryType.RealEstateDailyRentApartments));
    }

    [Fact]
    public void ExternalsOf_ShouldGiveAVerticalTheUnionOfItsChildren()
    {
        var children = Categories.ChildrenOf(OlxInternalCategoryType.RealEstate);

        children.Should().NotBeEmpty();
        Categories.ExternalsOf(OlxInternalCategoryType.RealEstate)
            .Should().BeEquivalentTo(children.SelectMany(child => Categories.ExternalsOf(child)));
        Categories.ExternalsOf(OlxInternalCategoryType.Jobs).Should().Equal(OlxExternalCategoryType.Jobs);
    }

    [Fact]
    public void InternalOf_ShouldGiveACategoryUnderAMappedOneThatOnesLeaf()
    {
        Categories.InternalOf(OlxExternalCategoryType.RealEstateApartmentsLongTermRent).Should().Be(OlxInternalCategoryType.RealEstateApartmentsRental);
        Categories.InternalOf(OlxExternalCategoryType.RealEstateApartmentsLongTermRentRooms).Should().Be(OlxInternalCategoryType.RealEstateApartmentsRental);
        Categories.InternalOf(OlxExternalCategoryType.JobsEducationTutor).Should().Be(OlxInternalCategoryType.JobsVacancies);
        Categories.InternalOf(OlxExternalCategoryType.FreeGiveaway).Should().Be(OlxInternalCategoryType.OtherGiveaways);
        Categories.InternalOf(OlxExternalCategoryType.Exchange).Should().Be(OlxInternalCategoryType.OtherBarter);
    }

    [Fact]
    public void InternalOf_ShouldGiveEveryOlxCategoryAtOrBelowAMappedOneItsLeaf_AndNullAboveEveryMappedOne()
    {
        var ownerOfPath = OlxCategories.Map
            .SelectMany(pair => pair.Value.Select(member => (Path: PathOf(Categories.RouteOf(member)), Owner: pair.Key)))
            .ToDictionary(row => row.Path, row => row.Owner, StringComparer.Ordinal);

        foreach (var category in OlxCategories.External)
        {
            var path = PathOf(category.Route);
            var expected = new[] { path }.Concat(Ancestors(path)).Where(ownerOfPath.ContainsKey)
                .Select(found => (OlxInternalCategoryType?)ownerOfPath[found]).FirstOrDefault();

            Categories.InternalOf(category.Category).Should().Be(expected, category.Category.ToString());
        }

        Categories.InternalOf(OlxExternalCategoryType.RealEstate).Should().BeNull();
        Categories.InternalOf(OlxExternalCategoryType.RealEstateApartments).Should().BeNull();
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", OlxExternalCategoryType.RealEstateApartmentsSale)]
    [InlineData("https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/", OlxExternalCategoryType.RealEstateApartmentsLongTermRentRooms)]
    [InlineData("/rabota/", OlxExternalCategoryType.Jobs)]
    public void TryFindExternal_ShouldFindTheDeepestOlxCategory(string pathOrUrl, OlxExternalCategoryType expected)
    {
        Categories.TryFindExternal(pathOrUrl, out var found).Should().BeTrue();
        found.Should().Be(expected);
        Categories.TryFindExternal("https://www.olx.kz/rabota/", out _).Should().BeFalse();
    }

    [Fact]
    public void ToRef_ShouldNameTheOlxSourceTheLayerAndTheMember()
    {
        var external = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef();
        var inner = OlxInternalCategoryType.RealEstateApartmentsRental.ToRef();

        external.Should().Be(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, "RealEstateApartmentsSale"));
        inner.Should().Be(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "RealEstateApartmentsRental"));
        JsonSerializer.Serialize(inner).Should().Be("""{"source":"olx_uz_website","layerType":"internal","key":"RealEstateApartmentsRental"}""");
    }

    [Fact]
    public void ToRef_ShouldGiveEveryMemberAKeyThatParsesBackToIt()
    {
        foreach (var member in Enum.GetValues<OlxExternalCategoryType>())
            Enum.Parse<OlxExternalCategoryType>(member.ToRef().Key).Should().Be(member);
        foreach (var member in Enum.GetValues<OlxInternalCategoryType>())
            Enum.Parse<OlxInternalCategoryType>(member.ToRef().Key).Should().Be(member);
    }

    [Fact]
    public void Enums_ShouldSerializeByName_NotAsANumber()
    {
        JsonSerializer.Serialize(OlxExternalCategoryType.RealEstateApartmentsSale).Should().Be("\"RealEstateApartmentsSale\"");
        JsonSerializer.Serialize(OlxInternalCategoryType.RealEstateApartmentsRental).Should().Be("\"RealEstateApartmentsRental\"");
        JsonSerializer.Deserialize<OlxInternalCategoryType>("\"OtherBarter\"").Should().Be(OlxInternalCategoryType.OtherBarter);
    }

    private static string PathOf(string route) => CategoryRoute.RelativePathOf(route)!;

    private static IEnumerable<string> Ancestors(string path)
    {
        for (var cut = path.LastIndexOf('/'); cut > 0; cut = path.LastIndexOf('/', cut - 1))
            yield return path[..cut];
    }

    private static bool IsAtOrAbove(string ancestor, string path) =>
        path == ancestor || path.StartsWith(ancestor + "/", StringComparison.Ordinal);
}
