using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Mappers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Olx;

/// <summary>Pins OLX.uz's declared categories: the validator checks the declaration data, so
/// <see cref="OlxCategories.Current"/> trusts it, and these tests pin what the lookups give on it.</summary>
public sealed class OlxCategoriesTests
{
    private static readonly PostSourceCategories<OlxExternalCategoryType, OlxInternalCategoryType> Categories = OlxCategories.Current;

    [Fact]
    public void Current_ShouldBeValid_ByThePostSourceCategoriesValidator()
    {
        var validator = new PostSourceCategoriesValidator<OlxExternalCategoryType, OlxInternalCategoryType>();

        var result = validator.Validate(OlxCategories.Current);

        result.IsValid.Should().BeTrue(string.Join(Environment.NewLine, result.Errors.Select(error => error.ErrorMessage)));
    }

    [Fact]
    public void Declarations_ShouldHoldOlxs917CategoriesAndTheCurated89()
    {
        OlxCategories.External.Should().HaveCount(917);
        OlxCategories.Internal.Should().HaveCount(89);
        OlxCategories.External.Should().OnlyContain(category => category.Route.StartsWith('/') && category.Route.EndsWith('/'));
    }

    [Fact]
    public void External_ShouldKeepOlxsOrder_FromTheTopCategories()
    {
        OlxCategories.External[0].Should().Be(new ExternalCategory<OlxExternalCategoryType>(OlxExternalCategoryType.Electronics, "/elektronika/"));
        OlxCategories.External.Single(category => category.Category == OlxExternalCategoryType.RealEstateApartments).Route
            .Should().Be("/nedvizhimost/kvartiry/");
    }

    [Fact]
    public void Internal_ShouldHoldTwelveVerticalsWithNoParent()
    {
        var verticals = OlxCategories.Internal.Where(category => category.Parent is null).Select(category => category.Category).ToList();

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
    public void Mapper_ShouldMapALeafToItsOlxCategories_AndAParentToNone()
    {
        Categories.Mapper.Should().BeOfType<OlxCategoryMapper>();
        Categories.Mapper.Map(OlxInternalCategoryType.RealEstateAccommodation).Should().Equal(
            OlxExternalCategoryType.RealEstateDailyRentHostels, OlxExternalCategoryType.RealEstateDailyRentHotels,
            OlxExternalCategoryType.RealEstateDailyRentSanatoriumsResorts);
        Categories.Mapper.Map(OlxInternalCategoryType.OtherBarter).Should().Equal(OlxExternalCategoryType.Exchange);
        Categories.Mapper.Map(OlxInternalCategoryType.RealEstateApartments).Should().BeEmpty();
        Categories.Mapper.Map(OlxInternalCategoryType.RealEstate).Should().BeEmpty();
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
        var ownerOfPath = OlxCategories.Internal
            .SelectMany(row => Categories.Mapper.Map(row.Category)
                .Select(member => (Path: PathOf(Categories.RouteOf(member)), Owner: row.Category)))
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
}
