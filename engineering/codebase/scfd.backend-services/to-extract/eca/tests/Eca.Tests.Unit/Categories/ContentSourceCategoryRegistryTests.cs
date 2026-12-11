using System.Collections.Frozen;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Attributes;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Registries;

namespace Eca.Tests.Unit.Categories;

/// <summary>Pins what a registry's categories read from a small pair of enums, and each declaration error.</summary>
public sealed class ContentSourceCategoryRegistryTests
{
    private static readonly Uri SourceUrl = new("https://www.olx.uz/");

    private static readonly ContentSourceCategoryRegistry<ShopExternalType, ShopInternalType> Categories = new(SourceUrl);

    [Fact]
    public void RouteOf_ShouldGiveTheRouteAsDeclared()
    {
        Categories.RouteOf(ShopExternalType.EstateFlatsSale).Should().Be("/nedvizhimost/kvartiry/prodazha/");
        Categories.RouteOf(ShopExternalType.Jobs).Should().Be("/rabota/");
    }

    [Fact]
    public void RouteOf_ShouldRefuseACategoryThatIsNoMemberOfTheEnum()
    {
        var undefined = () => Categories.RouteOf((ShopExternalType)99);

        undefined.Should().Throw<ArgumentException>().WithMessage("*external categories lack*");
    }

    [Fact]
    public void RouteOf_ShouldRefuseAMemberThatCarriesNoRoute()
    {
        var categories = new ContentSourceCategoryRegistry<RuleBreakExternalType, RuleBreakInternalType>(SourceUrl);

        var unrouted = () => categories.RouteOf(RuleBreakExternalType.Gifts);

        unrouted.Should().Throw<ArgumentException>().WithMessage("*Gifts*no route*");
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/", ShopExternalType.EstateFlatsSale)]
    [InlineData("/nedvizhimost/kvartiry/prodazha", ShopExternalType.EstateFlatsSale)]
    [InlineData("/nedvizhimost/kvartiry/prodazha/?page=2#top", ShopExternalType.EstateFlatsSale)]
    [InlineData("/nedvizhimost/", ShopExternalType.Estate)]
    [InlineData("/rabota/voditeli/", ShopExternalType.JobsDrivers)]
    public void TryFindExternal_ShouldFindTheCategoryOfARoute(string path, ShopExternalType expected)
    {
        Categories.TryFindExternal(path, out var found).Should().BeTrue();
        found.Should().Be(expected);
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", ShopExternalType.EstateFlatsSale)]
    [InlineData("/nedvizhimost/kvartiry/arenda/komnaty/tashkent/yunusabad/", ShopExternalType.EstateFlatsRentRooms)]
    [InlineData("/nedvizhimost/kvartiry/arenda/tashkent/", ShopExternalType.EstateFlatsRent)]
    [InlineData("/nedvizhimost/zemlja/", ShopExternalType.Estate)]
    [InlineData("/rabota/voditeli/tashkent/", ShopExternalType.JobsDrivers)]
    public void TryFindExternal_ShouldFindTheDeepestCategoryWhoseRouteIsASegmentPrefix(string path, ShopExternalType expected)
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
    [InlineData("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/?search=1", true, ShopExternalType.EstateFlatsSale)]
    [InlineData("https://olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/", true, ShopExternalType.EstateFlatsSale)]
    [InlineData("http://WWW.OLX.UZ/rabota/", true, ShopExternalType.Jobs)]
    [InlineData("https://WWW.Olx.Uz/rabota/voditeli/", true, ShopExternalType.JobsDrivers)]
    [InlineData("ftp://www.olx.uz/rabota/", false, (ShopExternalType)0)]
    [InlineData("https://www.olx.kz/nedvizhimost/kvartiry/prodazha/", false, (ShopExternalType)0)]
    [InlineData("https://example.com/nedvizhimost/", false, (ShopExternalType)0)]
    [InlineData("https://notolx.uz/nedvizhimost/", false, (ShopExternalType)0)]
    public void TryFindExternal_ShouldFindAUrlOnTheSourceHostOnly(string url, bool found, ShopExternalType expected)
    {
        Categories.TryFindExternal(url, out var category).Should().Be(found);
        category.Should().Be(expected);
    }

    [Fact]
    public void ParentOf_ShouldGiveTheParent_AndNullForATopCategory()
    {
        Categories.ParentOf(ShopInternalType.FlatsRental).Should().Be(ShopInternalType.Flats);
        Categories.ParentOf(ShopInternalType.Flats).Should().Be(ShopInternalType.Estate);
        Categories.ParentOf(ShopInternalType.Estate).Should().BeNull();
    }

    [Fact]
    public void ChildrenOf_ShouldListTheChildrenInMemberOrder_EvenWhenAParentIsDeclaredAfterItsChild()
    {
        Categories.ChildrenOf(ShopInternalType.Flats).Should().Equal(
            ShopInternalType.FlatsSale, ShopInternalType.FlatsRental, ShopInternalType.FlatsDaily);
        Categories.ChildrenOf(ShopInternalType.Estate).Should().Equal(ShopInternalType.Flats);
        Categories.ChildrenOf(ShopInternalType.FlatsSale).Should().BeEmpty();
    }

    [Fact]
    public void TheInternalLookups_ShouldRefuseACategoryThatIsNoMemberOfTheEnum()
    {
        var parent = () => Categories.ParentOf((ShopInternalType)99);
        var children = () => Categories.ChildrenOf((ShopInternalType)99);
        var externals = () => Categories.ExternalsOf((ShopInternalType)99);
        var routes = () => Categories.RoutesFor((ShopInternalType)99);

        parent.Should().Throw<ArgumentException>().WithMessage("*internal categories lack*");
        children.Should().Throw<ArgumentException>();
        externals.Should().Throw<ArgumentException>();
        routes.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ExternalsOf_ShouldGiveALeafItsMappedCategories()
    {
        Categories.ExternalsOf(ShopInternalType.FlatsRental).Should().Equal(ShopExternalType.EstateFlatsRent);
        Categories.ExternalsOf(ShopInternalType.Vacancies).Should().Equal(ShopExternalType.Jobs);
    }

    [Fact]
    public void ExternalsOf_ShouldGiveAParentTheUnionOfItsDescendants_ChildByChildInMemberOrder()
    {
        Categories.ExternalsOf(ShopInternalType.Flats).Should().Equal(
            ShopExternalType.EstateFlatsSale, ShopExternalType.EstateFlatsRent, ShopExternalType.EstateDailyFlats);
        Categories.ExternalsOf(ShopInternalType.Estate).Should().Equal(Categories.ExternalsOf(ShopInternalType.Flats));
        Categories.ExternalsOf(ShopInternalType.Work).Should().Equal(ShopExternalType.Jobs);
    }

    [Fact]
    public void RoutesFor_ShouldGiveTheRoutesOfTheCoveredCategories()
    {
        Categories.RoutesFor(ShopInternalType.Flats).Should().Equal(
            "/nedvizhimost/kvartiry/prodazha/", "/nedvizhimost/kvartiry/arenda/", "/nedvizhimost/posutochno/kvartiry/");
        Categories.RoutesFor(ShopInternalType.FlatsSale).Should().Equal("/nedvizhimost/kvartiry/prodazha/");
    }

    [Fact]
    public void InternalOf_ShouldGiveAMappedCategoryItsLeaf()
    {
        Categories.InternalOf(ShopExternalType.EstateFlatsSale).Should().Be(ShopInternalType.FlatsSale);
        Categories.InternalOf(ShopExternalType.Jobs).Should().Be(ShopInternalType.Vacancies);
    }

    [Fact]
    public void InternalOf_ShouldGiveACategoryUnderAMappedOneThatOnesLeaf()
    {
        Categories.InternalOf(ShopExternalType.EstateFlatsRentRooms).Should().Be(ShopInternalType.FlatsRental);
        Categories.InternalOf(ShopExternalType.JobsDrivers).Should().Be(ShopInternalType.Vacancies);
    }

    [Fact]
    public void InternalOf_ShouldGiveNull_WhenNeitherTheCategoryNorAnAncestorIsMapped()
    {
        Categories.InternalOf(ShopExternalType.Estate).Should().BeNull();
        Categories.InternalOf(ShopExternalType.EstateFlats).Should().BeNull();
        Categories.InternalOf(ShopExternalType.EstateDaily).Should().BeNull();
    }

    [Fact]
    public void InternalOf_ShouldRefuseACategoryThatIsNoMemberOfTheEnum()
    {
        var undefined = () => Categories.InternalOf((ShopExternalType)99);

        undefined.Should().Throw<ArgumentException>().WithMessage("*external categories lack*");
    }

    [Fact]
    public void Constructor_ShouldRefuseANullSourceUrl_AndARelativeOne()
    {
        var noUrl = () => new ContentSourceCategoryRegistry<ShopExternalType, ShopInternalType>(null!);
        var relative = () => new ContentSourceCategoryRegistry<ShopExternalType, ShopInternalType>(new Uri("/olx", UriKind.Relative));

        noUrl.Should().Throw<ArgumentNullException>();
        relative.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Routes_Parents_AndMappings_ShouldGiveTheAttributes_AsFrozenMapsInNoPromisedOrder()
    {
        // A frozen dictionary keeps no insertion order, so the keys are compared as sets.
        FrozenDictionary<ShopExternalType, string> routes = Categories.Routes;
        FrozenDictionary<ShopInternalType, ShopInternalType> parents = Categories.Parents;
        FrozenDictionary<ShopInternalType, IReadOnlyList<ShopExternalType>> mappings = Categories.Mappings;

        routes.Keys.Should().BeEquivalentTo(Enum.GetValues<ShopExternalType>());
        routes[ShopExternalType.EstateFlatsSale].Should().Be("/nedvizhimost/kvartiry/prodazha/");

        parents.Keys.Should().BeEquivalentTo(new[]
        {
            ShopInternalType.FlatsSale, ShopInternalType.Flats, ShopInternalType.FlatsRental, ShopInternalType.FlatsDaily, ShopInternalType.Vacancies,
        });
        parents[ShopInternalType.Flats].Should().Be(ShopInternalType.Estate);
        parents.Should().NotContainKey(ShopInternalType.Estate).And.NotContainKey(ShopInternalType.Work);

        mappings.Keys.Should().BeEquivalentTo(new[]
        {
            ShopInternalType.FlatsSale, ShopInternalType.FlatsRental, ShopInternalType.FlatsDaily, ShopInternalType.Vacancies,
        });
        mappings[ShopInternalType.FlatsDaily].Should().Equal(ShopExternalType.EstateDailyFlats);
        mappings.Should().NotContainKey(ShopInternalType.Flats);
    }

    [Fact]
    public void Constructor_ShouldTolerateRuleBreaks_LeavingThemToTheValidator()
    {
        var categories = new ContentSourceCategoryRegistry<RuleBreakExternalType, RuleBreakInternalType>(SourceUrl);

        categories.Routes.Keys.Should().BeEquivalentTo(new[]
        {
            RuleBreakExternalType.Jobs, RuleBreakExternalType.JobsAgain, RuleBreakExternalType.Estate,
        });
        categories.Routes.Should().NotContainKey(RuleBreakExternalType.Gifts);
        categories.RouteOf(RuleBreakExternalType.Jobs).Should().Be("/rabota/");
        categories.TryFindExternal("/rabota/", out var found).Should().BeTrue();
        found.Should().Be(RuleBreakExternalType.Jobs);
        categories.TryFindExternal("https://example.com/x/", out _).Should().BeFalse();
        categories.ParentOf(RuleBreakInternalType.Flats).Should().Be(RuleBreakInternalType.Flats);
        categories.Mappings[RuleBreakInternalType.Flats].Should().Equal(
            RuleBreakExternalType.Jobs, RuleBreakExternalType.Jobs, RuleBreakExternalType.Gifts);
        categories.ExternalsOf(RuleBreakInternalType.Flats).Should().Equal(RuleBreakExternalType.Jobs);
        categories.ExternalsOf(RuleBreakInternalType.Work).Should().BeEmpty();
        categories.InternalOf(RuleBreakExternalType.Jobs).Should().Be(RuleBreakInternalType.Flats);
        categories.InternalOf(RuleBreakExternalType.Gifts).Should().BeNull();
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTwoExternalMembersShareAValue()
    {
        var shared = () => new ContentSourceCategoryRegistry<SharedValueExternalType, ShopInternalType>(SourceUrl);

        shared.Should().Throw<InvalidOperationException>().Which.Message
            .Should().ContainAll("SharedValueExternalType", "First", "Second", "value");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTwoInternalMembersShareAValue()
    {
        var shared = () => new ContentSourceCategoryRegistry<ShopExternalType, SharedValueInternalType>(SourceUrl);

        shared.Should().Throw<InvalidOperationException>().Which.Message
            .Should().ContainAll("SharedValueInternalType", "First", "Second", "value");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAParentIsNoDefinedInternalMember()
    {
        var undefined = () => new ContentSourceCategoryRegistry<ShopExternalType, UndefinedParentInternalType>(SourceUrl);

        undefined.Should().Throw<InvalidOperationException>()
            .WithMessage("*UndefinedParentInternalType.Child*[ContentSourceCategoryParent]*42*");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAParentIsAMemberOfAnotherEnum()
    {
        var foreign = () => new ContentSourceCategoryRegistry<ShopExternalType, ForeignParentInternalType>(SourceUrl);

        foreign.Should().Throw<InvalidOperationException>()
            .WithMessage("*ForeignParentInternalType.Child*[ContentSourceCategoryParent]*ShopExternalType*");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAMappedExternalIsNoDefinedExternalMember()
    {
        var undefined = () => new ContentSourceCategoryRegistry<ShopExternalType, UndefinedMappingInternalType>(SourceUrl);

        undefined.Should().Throw<InvalidOperationException>()
            .WithMessage("*UndefinedMappingInternalType.Leaf*[ContentSourceCategoryExternals]*99*");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAMappedExternalIsAMemberOfAnotherEnum()
    {
        var foreign = () => new ContentSourceCategoryRegistry<ShopExternalType, ForeignMappingInternalType>(SourceUrl);

        foreign.Should().Throw<InvalidOperationException>()
            .WithMessage("*ForeignMappingInternalType.Leaf*[ContentSourceCategoryExternals]*ForeignMappingInternalType*");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAnExternalMemberCarriesAParent()
    {
        var parented = () => new ContentSourceCategoryRegistry<ParentedExternalType, ShopInternalType>(SourceUrl);

        parented.Should().Throw<InvalidOperationException>()
            .WithMessage("*ParentedExternalType.Estate*external*remove [ContentSourceCategoryParent]*");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAnExternalMemberCarriesContentSourceCategoryExternals()
    {
        var mapping = () => new ContentSourceCategoryRegistry<MappingExternalType, ShopInternalType>(SourceUrl);

        mapping.Should().Throw<InvalidOperationException>()
            .WithMessage("*MappingExternalType.Estate*external*remove [ContentSourceCategoryExternals]*");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAnInternalMemberCarriesARoute()
    {
        var routed = () => new ContentSourceCategoryRegistry<ShopExternalType, RoutedInternalType>(SourceUrl);

        routed.Should().Throw<InvalidOperationException>()
            .WithMessage("*RoutedInternalType.Estate*internal*remove [ContentSourceCategoryRoute]*");
    }

    public enum ShopExternalType
    {
        [ContentSourceCategoryRoute("/nedvizhimost/")]
        Estate = 1,

        [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/")]
        EstateFlats,

        [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/arenda/")]
        EstateFlatsRent,

        [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/arenda/komnaty/")]
        EstateFlatsRentRooms,

        [ContentSourceCategoryRoute("/nedvizhimost/kvartiry/prodazha/")]
        EstateFlatsSale,

        [ContentSourceCategoryRoute("/nedvizhimost/posutochno/")]
        EstateDaily,

        [ContentSourceCategoryRoute("/nedvizhimost/posutochno/kvartiry/")]
        EstateDailyFlats,

        [ContentSourceCategoryRoute("/rabota/")]
        Jobs,

        [ContentSourceCategoryRoute("/rabota/voditeli/")]
        JobsDrivers,
    }

    public enum ShopInternalType
    {
        [ContentSourceCategoryParent(ShopInternalType.Flats)]
        [ContentSourceCategoryExternals(ShopExternalType.EstateFlatsSale)]
        FlatsSale = 1,

        [ContentSourceCategoryParent(ShopInternalType.Estate)]
        Flats,

        Estate,

        [ContentSourceCategoryParent(ShopInternalType.Flats)]
        [ContentSourceCategoryExternals(ShopExternalType.EstateFlatsRent)]
        FlatsRental,

        [ContentSourceCategoryParent(ShopInternalType.Flats)]
        [ContentSourceCategoryExternals(ShopExternalType.EstateDailyFlats)]
        FlatsDaily,

        Work,

        [ContentSourceCategoryParent(ShopInternalType.Work)]
        [ContentSourceCategoryExternals(ShopExternalType.Jobs)]
        Vacancies,
    }

    public enum RuleBreakExternalType
    {
        [ContentSourceCategoryRoute("/rabota/")]
        Jobs = 1,

        [ContentSourceCategoryRoute("/rabota/")]
        JobsAgain,

        [ContentSourceCategoryRoute("https://example.com/x/")]
        Estate,

        Gifts,
    }

    public enum RuleBreakInternalType
    {
        [ContentSourceCategoryParent(RuleBreakInternalType.Flats)]
        [ContentSourceCategoryExternals(RuleBreakExternalType.Jobs, RuleBreakExternalType.Jobs, RuleBreakExternalType.Gifts)]
        Flats = 1,

        [ContentSourceCategoryParent(RuleBreakInternalType.Flats)]
        [ContentSourceCategoryExternals(RuleBreakExternalType.Jobs)]
        Estate,

        Work,
    }

    public enum SharedValueExternalType
    {
        [ContentSourceCategoryRoute("/first/")]
        First = 1,

        [ContentSourceCategoryRoute("/second/")]
        Second = 1,
    }

    public enum SharedValueInternalType
    {
        First = 1,
        Second = 1,
    }

    public enum UndefinedParentInternalType
    {
        Top = 1,

        [ContentSourceCategoryParent((UndefinedParentInternalType)42)]
        Child,
    }

    public enum ForeignParentInternalType
    {
        Top = 1,

        [ContentSourceCategoryParent(ShopExternalType.Estate)]
        Child,
    }

    public enum UndefinedMappingInternalType
    {
        [ContentSourceCategoryExternals(ShopExternalType.Jobs, (ShopExternalType)99)]
        Leaf = 1,
    }

    public enum ForeignMappingInternalType
    {
        [ContentSourceCategoryExternals(ForeignMappingInternalType.Leaf)]
        Leaf = 1,
    }

    public enum ParentedExternalType
    {
        [ContentSourceCategoryRoute("/nedvizhimost/")]
        [ContentSourceCategoryParent(ShopInternalType.Estate)]
        Estate = 1,
    }

    public enum MappingExternalType
    {
        [ContentSourceCategoryRoute("/nedvizhimost/")]
        [ContentSourceCategoryExternals(MappingExternalType.Estate)]
        Estate = 1,
    }

    public enum RoutedInternalType
    {
        [ContentSourceCategoryRoute("/nedvizhimost/")]
        Estate = 1,
    }
}
