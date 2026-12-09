using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the lookups of a registry's categories over a small OLX-shaped pair of enums: routes, the deepest route
/// match, the host check, the tree, what a parent covers and the internal leaf of an external category.</summary>
public sealed class PostSourceCategoriesTests
{
    private static readonly Uri SourceUrl = new("https://www.olx.uz/");

    private static readonly PostSourceCategories<ShopExternal, ShopInternal> Categories = new(
        SourceUrl,
        [
            new(ShopExternal.Estate, "/nedvizhimost/"),
            new(ShopExternal.EstateFlats, "/nedvizhimost/kvartiry/"),
            new(ShopExternal.EstateFlatsRent, "/nedvizhimost/kvartiry/arenda/"),
            new(ShopExternal.EstateFlatsRentRooms, "/nedvizhimost/kvartiry/arenda/komnaty/"),
            new(ShopExternal.EstateFlatsSale, "/nedvizhimost/kvartiry/prodazha/"),
            new(ShopExternal.EstateDaily, "/nedvizhimost/posutochno/"),
            new(ShopExternal.EstateDailyFlats, "/nedvizhimost/posutochno/kvartiry/"),
            new(ShopExternal.Jobs, "/rabota/"),
            new(ShopExternal.JobsDrivers, "/rabota/voditeli/"),
        ],
        [
            new(ShopInternal.FlatsSale, ShopInternal.Flats),
            new(ShopInternal.Flats, ShopInternal.Estate),
            new(ShopInternal.Estate, null),
            new(ShopInternal.FlatsRental, ShopInternal.Flats),
            new(ShopInternal.FlatsDaily, ShopInternal.Flats),
            new(ShopInternal.Work, null),
            new(ShopInternal.Vacancies, ShopInternal.Work),
        ],
        new DictionaryCategoryMapper<ShopInternal, ShopExternal>(new Dictionary<ShopInternal, ShopExternal[]>
        {
            [ShopInternal.FlatsRental] = [ShopExternal.EstateFlatsRent],
            [ShopInternal.FlatsSale] = [ShopExternal.EstateFlatsSale],
            [ShopInternal.FlatsDaily] = [ShopExternal.EstateDailyFlats],
            [ShopInternal.Vacancies] = [ShopExternal.Jobs],
        }));

    [Fact]
    public void RouteOf_ShouldGiveTheRouteAsDeclared()
    {
        Categories.RouteOf(ShopExternal.EstateFlatsSale).Should().Be("/nedvizhimost/kvartiry/prodazha/");
        Categories.RouteOf(ShopExternal.Jobs).Should().Be("/rabota/");
    }

    [Fact]
    public void RouteOf_ShouldRefuseACategoryTheRegistryDidNotDeclare()
    {
        var undeclared = () => Categories.RouteOf((ShopExternal)99);

        undeclared.Should().Throw<ArgumentException>().WithMessage("*external categories lack*");
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/", ShopExternal.EstateFlatsSale)]
    [InlineData("/nedvizhimost/kvartiry/prodazha", ShopExternal.EstateFlatsSale)]
    [InlineData("/nedvizhimost/kvartiry/prodazha/?page=2#top", ShopExternal.EstateFlatsSale)]
    [InlineData("/nedvizhimost/", ShopExternal.Estate)]
    [InlineData("/rabota/voditeli/", ShopExternal.JobsDrivers)]
    public void TryFindExternal_ShouldFindTheCategoryOfARoute(string path, ShopExternal expected)
    {
        Categories.TryFindExternal(path, out var found).Should().BeTrue();
        found.Should().Be(expected);
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", ShopExternal.EstateFlatsSale)]
    [InlineData("/nedvizhimost/kvartiry/arenda/komnaty/tashkent/yunusabad/", ShopExternal.EstateFlatsRentRooms)]
    [InlineData("/nedvizhimost/kvartiry/arenda/tashkent/", ShopExternal.EstateFlatsRent)]
    [InlineData("/nedvizhimost/zemlja/", ShopExternal.Estate)]
    [InlineData("/rabota/voditeli/tashkent/", ShopExternal.JobsDrivers)]
    public void TryFindExternal_ShouldFindTheDeepestCategoryWhoseRouteIsASegmentPrefix(string path, ShopExternal expected)
    {
        Categories.TryFindExternal(path, out var found).Should().BeTrue();
        found.Should().Be(expected);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/elektronika/")]
    [InlineData("/nedvizhimost-2/")]
    [InlineData("/rabotaem/")]
    public void TryFindExternal_ShouldFindNothing_WhenNoRouteIsASegmentPrefix(string path)
    {
        Categories.TryFindExternal(path, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/?search=1", true, ShopExternal.EstateFlatsSale)]
    [InlineData("https://olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/", true, ShopExternal.EstateFlatsSale)]
    [InlineData("http://WWW.OLX.UZ/rabota/", true, ShopExternal.Jobs)]
    [InlineData("https://www.olx.kz/nedvizhimost/kvartiry/prodazha/", false, (ShopExternal)0)]
    [InlineData("https://example.com/nedvizhimost/", false, (ShopExternal)0)]
    [InlineData("https://notolx.uz/nedvizhimost/", false, (ShopExternal)0)]
    public void TryFindExternal_ShouldFindAUrlOnTheSourceHostOnly(string url, bool found, ShopExternal expected)
    {
        Categories.TryFindExternal(url, out var category).Should().Be(found);
        category.Should().Be(expected);
    }

    [Fact]
    public void ParentOf_ShouldGiveTheParent_AndNullForATopCategory()
    {
        Categories.ParentOf(ShopInternal.FlatsRental).Should().Be(ShopInternal.Flats);
        Categories.ParentOf(ShopInternal.Flats).Should().Be(ShopInternal.Estate);
        Categories.ParentOf(ShopInternal.Estate).Should().BeNull();
    }

    [Fact]
    public void ChildrenOf_ShouldListTheChildrenInDeclarationOrder_EvenWhenAParentIsDeclaredAfterItsChild()
    {
        Categories.ChildrenOf(ShopInternal.Flats).Should().Equal(ShopInternal.FlatsSale, ShopInternal.FlatsRental, ShopInternal.FlatsDaily);
        Categories.ChildrenOf(ShopInternal.Estate).Should().Equal(ShopInternal.Flats);
        Categories.ChildrenOf(ShopInternal.FlatsSale).Should().BeEmpty();
    }

    [Fact]
    public void TheInternalLookups_ShouldRefuseACategoryTheRegistryDidNotDeclare()
    {
        var parent = () => Categories.ParentOf((ShopInternal)99);
        var children = () => Categories.ChildrenOf((ShopInternal)99);
        var externals = () => Categories.ExternalsOf((ShopInternal)99);
        var routes = () => Categories.RoutesFor((ShopInternal)99);

        parent.Should().Throw<ArgumentException>().WithMessage("*internal categories lack*");
        children.Should().Throw<ArgumentException>();
        externals.Should().Throw<ArgumentException>();
        routes.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ExternalsOf_ShouldGiveALeafItsMappedCategories()
    {
        Categories.ExternalsOf(ShopInternal.FlatsRental).Should().Equal(ShopExternal.EstateFlatsRent);
        Categories.ExternalsOf(ShopInternal.Vacancies).Should().Equal(ShopExternal.Jobs);
    }

    [Fact]
    public void ExternalsOf_ShouldGiveAParentTheUnionOfItsDescendants_ChildByChildInDeclarationOrder()
    {
        Categories.ExternalsOf(ShopInternal.Flats).Should().Equal(
            ShopExternal.EstateFlatsSale, ShopExternal.EstateFlatsRent, ShopExternal.EstateDailyFlats);
        Categories.ExternalsOf(ShopInternal.Estate).Should().Equal(Categories.ExternalsOf(ShopInternal.Flats));
        Categories.ExternalsOf(ShopInternal.Work).Should().Equal(ShopExternal.Jobs);
    }

    [Fact]
    public void RoutesFor_ShouldGiveTheRoutesOfTheCoveredCategories()
    {
        Categories.RoutesFor(ShopInternal.Flats).Should().Equal(
            "/nedvizhimost/kvartiry/prodazha/", "/nedvizhimost/kvartiry/arenda/", "/nedvizhimost/posutochno/kvartiry/");
        Categories.RoutesFor(ShopInternal.FlatsSale).Should().Equal("/nedvizhimost/kvartiry/prodazha/");
    }

    [Fact]
    public void InternalOf_ShouldGiveAMappedCategoryItsLeaf()
    {
        Categories.InternalOf(ShopExternal.EstateFlatsSale).Should().Be(ShopInternal.FlatsSale);
        Categories.InternalOf(ShopExternal.Jobs).Should().Be(ShopInternal.Vacancies);
    }

    [Fact]
    public void InternalOf_ShouldGiveACategoryUnderAMappedOneThatOnesLeaf()
    {
        Categories.InternalOf(ShopExternal.EstateFlatsRentRooms).Should().Be(ShopInternal.FlatsRental);
        Categories.InternalOf(ShopExternal.JobsDrivers).Should().Be(ShopInternal.Vacancies);
    }

    [Fact]
    public void InternalOf_ShouldGiveNull_WhenNeitherTheCategoryNorAnAncestorIsMapped()
    {
        Categories.InternalOf(ShopExternal.Estate).Should().BeNull();
        Categories.InternalOf(ShopExternal.EstateFlats).Should().BeNull();
        Categories.InternalOf(ShopExternal.EstateDaily).Should().BeNull();
    }

    [Fact]
    public void InternalOf_ShouldRefuseACategoryTheRegistryDidNotDeclare()
    {
        var undeclared = () => Categories.InternalOf((ShopExternal)99);

        undeclared.Should().Throw<ArgumentException>().WithMessage("*external categories lack*");
    }

    [Fact]
    public void Constructor_ShouldRefuseANullDeclaration_AndARelativeSourceUrl()
    {
        var noUrl = () => new PostSourceCategories<ShopExternal, ShopInternal>(null!, [], [], Empty());
        var noExternal = () => new PostSourceCategories<ShopExternal, ShopInternal>(SourceUrl, null!, [], Empty());
        var noInternal = () => new PostSourceCategories<ShopExternal, ShopInternal>(SourceUrl, [], null!, Empty());
        var noMapper = () => new PostSourceCategories<ShopExternal, ShopInternal>(SourceUrl, [], [], null!);
        var relative = () => new PostSourceCategories<ShopExternal, ShopInternal>(new Uri("/olx", UriKind.Relative), [], [], Empty());

        noUrl.Should().Throw<ArgumentNullException>();
        noExternal.Should().Throw<ArgumentNullException>();
        noInternal.Should().Throw<ArgumentNullException>();
        noMapper.Should().Throw<ArgumentNullException>();
        relative.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Externals_Internals_AndMapper_ShouldGiveTheDeclarationsAsGiven()
    {
        ExternalCategory<ShopExternal>[] external =
            [new(ShopExternal.Jobs, "/rabota/"), new(ShopExternal.Jobs, "/rabota-2/")];
        InternalCategory<ShopInternal>[] internals =
            [new(ShopInternal.Work, null), new(ShopInternal.Vacancies, ShopInternal.Work)];
        var mapper = Empty();

        var categories = new PostSourceCategories<ShopExternal, ShopInternal>(SourceUrl, external, internals, mapper);

        categories.Externals.Should().Equal(external);
        categories.Internals.Should().Equal(internals);
        categories.Mapper.Should().BeSameAs(mapper);
    }

    [Fact]
    public void Constructor_ShouldTolerateBadDeclarations_TheFirstRowOfAMemberWinning()
    {
        var mapper = new DictionaryCategoryMapper<ShopInternal, ShopExternal>(new Dictionary<ShopInternal, ShopExternal[]>
        {
            [ShopInternal.Estate] = [ShopExternal.Jobs],
            [ShopInternal.Flats] = [ShopExternal.Jobs, ShopExternal.Jobs, (ShopExternal)99],
            [ShopInternal.Work] = [ShopExternal.Jobs],
        });

        var categories = new PostSourceCategories<ShopExternal, ShopInternal>(
            SourceUrl,
            [
                new(ShopExternal.Jobs, "/rabota/"),
                new(ShopExternal.Jobs, "/other/"),
                new(ShopExternal.Estate, "https://example.com/x/"),
            ],
            [
                new(ShopInternal.Flats, ShopInternal.Flats),
                new(ShopInternal.Flats, null),
                new(ShopInternal.Estate, ShopInternal.Flats),
                new(ShopInternal.Work, null),
            ],
            mapper);

        categories.RouteOf(ShopExternal.Jobs).Should().Be("/rabota/");
        categories.ParentOf(ShopInternal.Flats).Should().Be(ShopInternal.Flats);
        categories.ExternalsOf(ShopInternal.Flats).Should().Equal(ShopExternal.Jobs);
        categories.InternalOf(ShopExternal.Jobs).Should().Be(ShopInternal.Flats);
    }

    private static DictionaryCategoryMapper<ShopInternal, ShopExternal> Empty()
    {
        return new(new Dictionary<ShopInternal, ShopExternal[]>());
    }

    public enum ShopExternal
    {
        Estate = 1,
        EstateFlats,
        EstateFlatsRent,
        EstateFlatsRentRooms,
        EstateFlatsSale,
        EstateDaily,
        EstateDailyFlats,
        Jobs,
        JobsDrivers,
    }

    public enum ShopInternal
    {
        Estate = 1,
        Flats,
        FlatsRental,
        FlatsSale,
        FlatsDaily,
        Work,
        Vacancies,
    }
}
