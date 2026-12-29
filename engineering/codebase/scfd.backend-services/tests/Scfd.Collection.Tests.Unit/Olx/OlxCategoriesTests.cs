using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace Scfd.Collection.Tests.Unit.Olx;

/// <summary>Pins what the enum readers give on OLX.uz's declared categories.</summary>
public sealed class OlxCategoriesTests
{
    [Fact]
    public void Declarations_ShouldHoldOlxs917CategoriesAndTheCurated83()
    {
        EnumRoutes<OlxExternalCategoryType>.Routes.Should().HaveCount(917);
        Enum.GetValues<OlxExternalCategoryType>().Should().HaveCount(917);
        Enum.GetValues<OlxInternalCategoryType>().Should().HaveCount(83);
        EnumTree<OlxInternalCategoryType>.Parents.Should().HaveCount(70);
        EnumMap<OlxExternalCategoryType, OlxInternalCategoryType>.Sources.Should().HaveCount(72);
        EnumRoutes<OlxExternalCategoryType>.Routes.Values.Should().OnlyContain(route => route.StartsWith('/') && route.EndsWith('/'));
    }

    [Fact]
    public void Routes_ShouldHoldEveryOlxCategory_WithItsRoute()
    {
        // The routes are a frozen dictionary, which keeps no insertion order: the keys are compared as a set.
        EnumRoutes<OlxExternalCategoryType>.Routes.Keys.Should().BeEquivalentTo(Enum.GetValues<OlxExternalCategoryType>());
        EnumRoutes<OlxExternalCategoryType>.Routes[OlxExternalCategoryType.Electronics].Should().Be("/elektronika/");
        EnumRoutes<OlxExternalCategoryType>.Routes[OlxExternalCategoryType.RealEstateApartments].Should().Be("/nedvizhimost/kvartiry/");
    }

    [Fact]
    public void Parents_ShouldLeaveThirteenVerticalsWithNoParent()
    {
        var verticals = Enum.GetValues<OlxInternalCategoryType>().Where(category => !EnumTree<OlxInternalCategoryType>.Parents.ContainsKey(category)).ToList();

        verticals.Should().Equal(
            OlxInternalCategoryType.RealEstate, OlxInternalCategoryType.Transport, OlxInternalCategoryType.Electronics, OlxInternalCategoryType.HomeGarden,
            OlxInternalCategoryType.Fashion, OlxInternalCategoryType.Kids, OlxInternalCategoryType.Animals, OlxInternalCategoryType.HobbiesSport,
            OlxInternalCategoryType.Services, OlxInternalCategoryType.Business, OlxInternalCategoryType.Jobs,
            OlxInternalCategoryType.Giveaways, OlxInternalCategoryType.Barter);
    }

    [Fact]
    public void Internal_ShouldHoldADealInTheLeaf_AndEveryLeafUnderATopCategory()
    {
        EnumTree<OlxInternalCategoryType>.ParentOf(OlxInternalCategoryType.RealEstateApartmentsRental).Should().Be(OlxInternalCategoryType.RealEstate);
        EnumTree<OlxInternalCategoryType>.ChildrenOf(OlxInternalCategoryType.RealEstate).Should().HaveCount(15).And.Contain(
            [OlxInternalCategoryType.RealEstateApartmentsRental, OlxInternalCategoryType.RealEstateApartmentsSale,
             OlxInternalCategoryType.RealEstateApartmentsExchange, OlxInternalCategoryType.RealEstateApartmentsDailyRental]);
        EnumTree<OlxInternalCategoryType>.Parents.Values.Should().OnlyContain(parent => !EnumTree<OlxInternalCategoryType>.Parents.ContainsKey(parent));
    }

    [Fact]
    public void Mappings_ShouldMapALeafToItsOlxCategories_AndAParentToNone()
    {
        EnumMap<OlxExternalCategoryType, OlxInternalCategoryType>.Sources[OlxInternalCategoryType.RealEstateAccommodation].Should().Equal(
            OlxExternalCategoryType.RealEstateDailyRentHostels, OlxExternalCategoryType.RealEstateDailyRentHotels,
            OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts);
        EnumMap<OlxExternalCategoryType, OlxInternalCategoryType>.Sources[OlxInternalCategoryType.Barter].Should().Equal(OlxExternalCategoryType.Exchange);
        EnumMap<OlxExternalCategoryType, OlxInternalCategoryType>.Sources.Should().NotContainKey(OlxInternalCategoryType.RealEstate);
    }

    [Fact]
    public void RoutesOf_ShouldReturnItsLeafRoutesApartmentsFirst_WhenTheCategoryIsRealEstate()
    {
        var externals = EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.SourcesOf(OlxInternalCategoryType.RealEstate);

        externals.Should().HaveCount(17);
        externals.Take(4).Should().Equal(
            OlxExternalCategoryType.RealEstateApartmentsLongTermRent, OlxExternalCategoryType.RealEstateApartmentsSale,
            OlxExternalCategoryType.RealEstateApartmentsExchange, OlxExternalCategoryType.RealEstateDailyRentApartments);
        EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.RoutesOf(OlxInternalCategoryType.RealEstate).Should().HaveCount(17).And.Equal(externals.Select(member => EnumRoutes<OlxExternalCategoryType>.Routes[member]));
    }

    [Fact]
    public void SourcesOf_ShouldGiveTheJobsVerticalItsOneCategory()
    {
        EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.SourcesOf(OlxInternalCategoryType.Jobs).Should().Equal(OlxExternalCategoryType.Jobs);
    }

    [Theory]
    [InlineData(OlxExternalCategoryType.RealEstateApartmentsLongTermRent, OlxInternalCategoryType.RealEstateApartmentsRental)]
    [InlineData(OlxExternalCategoryType.RealEstateApartmentsLongTermRentRooms, OlxInternalCategoryType.RealEstateApartmentsRental)]
    [InlineData(OlxExternalCategoryType.JobsEducationTutor, OlxInternalCategoryType.JobsVacancies)]
    [InlineData(OlxExternalCategoryType.FreeGiveaway, OlxInternalCategoryType.Giveaways)]
    [InlineData(OlxExternalCategoryType.Exchange, OlxInternalCategoryType.Barter)]
    public void CurrentTargetOf_ShouldGiveACategoryUnderAMappedOneThatOnesLeaf(OlxExternalCategoryType external, OlxInternalCategoryType expected)
    {
        EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.CurrentTargetOf(external).Should().Be(expected);
    }

    [Theory]
    [InlineData(OlxExternalCategoryType.RealEstate)]
    [InlineData(OlxExternalCategoryType.RealEstateApartments)]
    public void CurrentTargetOf_ShouldGiveNull_ForAVerticalAboveEveryMappedCategory(OlxExternalCategoryType external)
    {
        EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.CurrentTargetOf(external).Should().BeNull();
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", OlxExternalCategoryType.RealEstateApartmentsSale)]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/", OlxExternalCategoryType.RealEstateApartmentsLongTermRentRooms)]
    [InlineData("/rabota/", OlxExternalCategoryType.Jobs)]
    public void TryFindDeepest_ShouldFindTheDeepestOlxCategory(string route, OlxExternalCategoryType expected)
    {
        EnumRoutes<OlxExternalCategoryType>.TryFindDeepest(route, out var found).Should().BeTrue();
        found.Should().Be(expected);
    }

    [Fact]
    public void Enums_ShouldGiveEveryMemberANameThatParsesBackToIt_AtAWireEdge()
    {
        foreach (var member in Enum.GetValues<OlxExternalCategoryType>())
            Enum.Parse<OlxExternalCategoryType>(member.ToString(), ignoreCase: false).Should().Be(member);
        foreach (var member in Enum.GetValues<OlxInternalCategoryType>())
            Enum.Parse<OlxInternalCategoryType>(member.ToString(), ignoreCase: false).Should().Be(member);
    }

    [Fact]
    public void Enums_ShouldSerializeByName_NotAsANumber()
    {
        JsonSerializer.Serialize(OlxExternalCategoryType.RealEstateApartmentsSale).Should().Be("\"RealEstateApartmentsSale\"");
        JsonSerializer.Serialize(OlxInternalCategoryType.RealEstateApartmentsRental).Should().Be("\"RealEstateApartmentsRental\"");
        JsonSerializer.Deserialize<OlxInternalCategoryType>("\"Barter\"").Should().Be(OlxInternalCategoryType.Barter);
    }
}
