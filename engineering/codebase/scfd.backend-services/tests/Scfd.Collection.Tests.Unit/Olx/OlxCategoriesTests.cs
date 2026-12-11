using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Parsers;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Registries;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Validators;

namespace Scfd.Collection.Tests.Unit.Olx;

/// <summary>Pins the lookups <see cref="OlxCategories.Current"/> gives on OLX.uz's declared categories.</summary>
public sealed class OlxCategoriesTests
{
    private static readonly ContentSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType> Categories = OlxCategories.Current;

    [Fact]
    public void Current_ShouldBeValid_ByTheContentSourceCategoryRegistryValidator()
    {
        var validator = new ContentSourceCategoryRegistryValidator<OlxExternalCategoryType, OlxInternalCategoryType>();

        var result = validator.Validate(OlxCategories.Current);

        result.IsValid.Should().BeTrue(string.Join(Environment.NewLine, result.Errors.Select(error => error.ErrorMessage)));
    }

    [Fact]
    public void Declarations_ShouldHoldOlxs917CategoriesAndTheCurated89()
    {
        Categories.Routes.Should().HaveCount(917);
        Enum.GetValues<OlxExternalCategoryType>().Should().HaveCount(917);
        Enum.GetValues<OlxInternalCategoryType>().Should().HaveCount(89);
        Categories.Parents.Should().HaveCount(77);
        Categories.Mappings.Should().HaveCount(72);
        Categories.Routes.Values.Should().OnlyContain(route => route.StartsWith('/') && route.EndsWith('/'));
    }

    [Fact]
    public void Routes_ShouldHoldEveryOlxCategory_WithItsRoute()
    {
        // The routes are a frozen dictionary, which keeps no insertion order: the keys are compared as a set.
        Categories.Routes.Keys.Should().BeEquivalentTo(Enum.GetValues<OlxExternalCategoryType>());
        Categories.Routes[OlxExternalCategoryType.Electronics].Should().Be("/elektronika/");
        Categories.Routes[OlxExternalCategoryType.RealEstateApartments].Should().Be("/nedvizhimost/kvartiry/");
    }

    [Fact]
    public void Parents_ShouldLeaveTwelveVerticalsWithNoParent()
    {
        var verticals = Enum.GetValues<OlxInternalCategoryType>().Where(category => !Categories.Parents.ContainsKey(category)).ToList();

        verticals.Should().Equal(
            OlxInternalCategoryType.RealEstate, OlxInternalCategoryType.Transport, OlxInternalCategoryType.Electronics, OlxInternalCategoryType.HomeGarden,
            OlxInternalCategoryType.Fashion, OlxInternalCategoryType.Kids, OlxInternalCategoryType.Animals, OlxInternalCategoryType.HobbiesSport,
            OlxInternalCategoryType.Services, OlxInternalCategoryType.Business, OlxInternalCategoryType.Jobs, OlxInternalCategoryType.Other);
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
    public void Mappings_ShouldMapALeafToItsOlxCategories_AndAParentToNone()
    {
        Categories.Mappings[OlxInternalCategoryType.RealEstateAccommodation].Should().Equal(
            OlxExternalCategoryType.RealEstateDailyRentHostels, OlxExternalCategoryType.RealEstateDailyRentHotels,
            OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts);
        Categories.Mappings[OlxInternalCategoryType.OtherBarter].Should().Equal(OlxExternalCategoryType.Exchange);
        Categories.Mappings.Should().NotContainKey(OlxInternalCategoryType.RealEstateApartments);
        Categories.Mappings.Should().NotContainKey(OlxInternalCategoryType.RealEstate);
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
        var ownerOfPath = Categories.Mappings
            .SelectMany(row => row.Value.Select(member => (Path: PathOf(Categories.RouteOf(member)), Owner: row.Key)))
            .ToDictionary(row => row.Path, row => row.Owner, StringComparer.Ordinal);

        foreach (var (category, route) in Categories.Routes)
        {
            var path = PathOf(route);
            var expected = new[] { path }.Concat(Ancestors(path)).Where(ownerOfPath.ContainsKey)
                .Select(found => (OlxInternalCategoryType?)ownerOfPath[found]).FirstOrDefault();

            Categories.InternalOf(category).Should().Be(expected, category.ToString());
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

        external.Should().Be(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, "RealEstateApartmentsSale"));
        inner.Should().Be(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.Internal, "RealEstateApartmentsRental"));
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

    private static string PathOf(string route) => ContentSourceCategoryPathParser.RelativePathOf(route)!;

    private static IEnumerable<string> Ancestors(string path)
    {
        for (var cut = path.LastIndexOf('/'); cut > 0; cut = path.LastIndexOf('/', cut - 1))
            yield return path[..cut];
    }
}
