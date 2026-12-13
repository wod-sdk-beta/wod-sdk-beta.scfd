using System.Collections.Frozen;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the routes an enum's members declare: exact and deepest lookups and the nesting.</summary>
public sealed class EnumRoutesTests
{
    public enum ShopType
    {
        [EnumRoute("/elektronika/")]
        Electronics,

        [EnumRoute("/elektronika/telefony/")]
        Phones,

        // Nests under Electronics: no route at /elektronika/noutbuki/ is declared.
        [EnumRoute("/elektronika/noutbuki/igrovye/")]
        GamingLaptops,

        [EnumRoute("/elektronika/telefony/aksessuary/")]
        PhoneAccessories,

        // A sibling of Phones: /elektronika/telefony/ is no prefix of it.
        [EnumRoute("/elektronika/telefony-2/")]
        PhonesTwo,

        [EnumRoute("/rabota/")]
        Jobs,

        Unrouted,

        // Declares the route of Jobs again: Jobs, declared first, is the member at it.
        [EnumRoute("/rabota/")]
        JobsAgain,

        [EnumRoute("/rabota/voditeli/")]
        Drivers,

        // Spelled without the trailing slash: no route nests under it.
        [EnumRoute("/uslugi")]
        Services,

        [EnumRoute("/uslugi/remont/")]
        Repairs,
    }

    private enum SharedType
    {
        [EnumRoute("/first/")]
        First = 1,

        [EnumRoute("/alias/")]
        Alias = 1,

        [EnumRoute("/second/")]
        Second = 2,
    }

    private enum BareType
    {
        Only,
    }

    private enum NullRouteType
    {
        [EnumRoute(null!)]
        Broken,
    }

    [EnumRoutePattern("^/[a-z]+/$")]
    private enum PatternedType
    {
        [EnumRoute("/one/")]
        One,

        // Breaks the declared pattern: the reader reads it all the same.
        [EnumRoute("/Two/Deep")]
        Two,
    }

    private enum MarkedType
    {
        [EnumRoute("/old/")]
        [RetiredBy(Fresh)]
        Old,

        [EnumRoute("/fresh/")]
        Fresh,

        [EnumRoute("/gone/")]
        [Retired]
        Gone,

        // Names a parent and a source, which no route reader takes: the route alone nests it.
        [EnumRoute("/other/")]
        [Parent(Fresh)]
        [MapsFrom(Fresh)]
        Other,
    }

    [EnumRoutePattern(null!)]
    private enum NullPatternType
    {
        [EnumRoute("/only/")]
        Only,
    }

    [Fact]
    public void Routes_ShouldGiveEachDeclaredRouteAsWritten_LeavingOutAMemberThatCarriesNone()
    {
        FrozenDictionary<ShopType, string> routes = EnumRoutes<ShopType>.Routes;

        routes.Keys.Should().BeEquivalentTo(Enum.GetValues<ShopType>().Where(member => member != ShopType.Unrouted));
        routes[ShopType.GamingLaptops].Should().Be("/elektronika/noutbuki/igrovye/");
        routes[ShopType.JobsAgain].Should().Be("/rabota/");
        routes[ShopType.Services].Should().Be("/uslugi");
    }

    [Fact]
    public void Members_ShouldGiveTheFirstDeclaredMemberAtEachRoute()
    {
        FrozenDictionary<string, ShopType> members = EnumRoutes<ShopType>.Members;

        members.Should().HaveCount(9);
        members["/rabota/"].Should().Be(ShopType.Jobs);
        members["/uslugi"].Should().Be(ShopType.Services);
        members.Should().NotContainKey("/rabota").And.NotContainKey("/uslugi/");
    }

    [Fact]
    public void Parents_ShouldGiveTheMemberAtTheNearestDeclaredPrefixOnASlashBoundary()
    {
        FrozenDictionary<ShopType, ShopType> parents = EnumRoutes<ShopType>.Parents;

        parents.Should().BeEquivalentTo(new Dictionary<ShopType, ShopType>
        {
            [ShopType.Phones] = ShopType.Electronics,
            [ShopType.GamingLaptops] = ShopType.Electronics,
            [ShopType.PhoneAccessories] = ShopType.Phones,
            [ShopType.PhonesTwo] = ShopType.Electronics,
            [ShopType.Drivers] = ShopType.Jobs,
        });
    }

    [Fact]
    public void Children_ShouldListEachRoutedMembersChildrenInDeclarationOrder()
    {
        FrozenDictionary<ShopType, IReadOnlyList<ShopType>> children = EnumRoutes<ShopType>.Children;

        children.Keys.Should().BeEquivalentTo(EnumRoutes<ShopType>.Routes.Keys);
        children[ShopType.Electronics].Should().Equal(ShopType.Phones, ShopType.GamingLaptops, ShopType.PhonesTwo);
        children[ShopType.Phones].Should().Equal(ShopType.PhoneAccessories);
        children[ShopType.Jobs].Should().Equal(ShopType.Drivers);
        children[ShopType.JobsAgain].Should().BeEmpty();
        children[ShopType.Services].Should().BeEmpty();
    }

    [Fact]
    public void RouteOf_ShouldGiveTheRouteAsDeclared_AndNullForAMemberThatCarriesNone()
    {
        EnumRoutes<ShopType>.RouteOf(ShopType.Phones).Should().Be("/elektronika/telefony/");
        EnumRoutes<ShopType>.RouteOf(ShopType.Unrouted).Should().BeNull();
        EnumRoutes<BareType>.RouteOf(BareType.Only).Should().BeNull();
    }

    [Fact]
    public void RouteOf_ShouldRefuseAValueThatIsNoMemberOfTheEnum()
    {
        var undefined = () => EnumRoutes<ShopType>.RouteOf((ShopType)99);

        undefined.Should().Throw<ArgumentException>().WithMessage("ShopType has no member 99*").Which.ParamName.Should().Be("value");
    }

    [Theory]
    [InlineData("/elektronika/", ShopType.Electronics)]
    [InlineData("/elektronika/telefony/aksessuary/", ShopType.PhoneAccessories)]
    [InlineData("/rabota/", ShopType.Jobs)]
    [InlineData("/uslugi", ShopType.Services)]
    public void TryFind_ShouldFindTheMemberAtADeclaredRoute(string route, ShopType expected)
    {
        EnumRoutes<ShopType>.TryFind(route, out var found).Should().BeTrue();
        found.Should().Be(expected);
    }

    [Theory]
    [InlineData("/elektronika")]
    [InlineData("/Elektronika/")]
    [InlineData("elektronika/")]
    [InlineData("/elektronika/?page=2")]
    [InlineData("https://www.olx.uz/elektronika/")]
    [InlineData("/elektronika/telefony/tashkent/")]
    [InlineData("/uslugi/")]
    [InlineData("")]
    public void TryFind_ShouldMissAnyOtherSpelling_AndANestedRoute(string route)
    {
        EnumRoutes<ShopType>.TryFind(route, out var found).Should().BeFalse();
        found.Should().Be(default(ShopType));
    }

    [Theory]
    [InlineData("/elektronika/telefony/", ShopType.Phones)]
    [InlineData("/elektronika/telefony/aksessuary/chekhly/tashkent/", ShopType.PhoneAccessories)]
    [InlineData("/elektronika/noutbuki/", ShopType.Electronics)]
    [InlineData("/elektronika/noutbuki/igrovye/asus/", ShopType.GamingLaptops)]
    [InlineData("/elektronika/telefony-3/", ShopType.Electronics)]
    [InlineData("/rabota/voditeli/tashkent/", ShopType.Drivers)]
    [InlineData("/rabota/povara/", ShopType.Jobs)]
    [InlineData("/uslugi", ShopType.Services)]
    [InlineData("/uslugi/remont/kvartiry/", ShopType.Repairs)]
    [InlineData("/rabota/voditeli", ShopType.Jobs)]
    [InlineData("/elektronika/telefony/aksessuary", ShopType.Phones)]
    public void TryFindDeepest_ShouldFindTheRouteItself_ElseItsLongestDeclaredPrefixEndingInASlash(string route, ShopType expected)
    {
        EnumRoutes<ShopType>.TryFindDeepest(route, out var found).Should().BeTrue();
        found.Should().Be(expected);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("")]
    [InlineData("/avto/")]
    [InlineData("/rabotaem/")]
    [InlineData("/Rabota/voditeli/")]
    [InlineData("rabota/voditeli/")]
    [InlineData("https://www.olx.uz/rabota/")]
    [InlineData("/uslugi/")]
    [InlineData("/uslugi/plotniki/")]
    public void TryFindDeepest_ShouldFindNothing_WhenNeitherTheRouteNorAPrefixEndingInASlashIsDeclared(string route)
    {
        EnumRoutes<ShopType>.TryFindDeepest(route, out var found).Should().BeFalse();
        found.Should().Be(default(ShopType));
    }

    [Fact]
    public void TryFind_AndTryFindDeepest_ShouldRefuseANullRoute()
    {
        var exact = () => EnumRoutes<ShopType>.TryFind(null!, out _);
        var deepest = () => EnumRoutes<ShopType>.TryFindDeepest(null!, out _);

        exact.Should().Throw<ArgumentNullException>();
        deepest.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ParentOf_ShouldGiveTheNearestDeclaredAncestor_AndNullForATopRouteOrNoRoute()
    {
        EnumRoutes<ShopType>.ParentOf(ShopType.PhoneAccessories).Should().Be(ShopType.Phones);
        EnumRoutes<ShopType>.ParentOf(ShopType.GamingLaptops).Should().Be(ShopType.Electronics);
        EnumRoutes<ShopType>.ParentOf(ShopType.Drivers).Should().Be(ShopType.Jobs);
        EnumRoutes<ShopType>.ParentOf(ShopType.Electronics).Should().BeNull();
        EnumRoutes<ShopType>.ParentOf(ShopType.JobsAgain).Should().BeNull();
        EnumRoutes<ShopType>.ParentOf(ShopType.Repairs).Should().BeNull();
        EnumRoutes<ShopType>.ParentOf(ShopType.Unrouted).Should().BeNull();
    }

    [Fact]
    public void ParentOf_ShouldRefuseAValueThatIsNoMemberOfTheEnum()
    {
        var undefined = () => EnumRoutes<ShopType>.ParentOf((ShopType)99);

        undefined.Should().Throw<ArgumentException>().WithMessage("ShopType has no member 99*").Which.ParamName.Should().Be("value");
    }

    [Fact]
    public void ChildrenOf_ShouldListTheChildrenInDeclarationOrder_AndNothingForALeafOrNoRoute()
    {
        EnumRoutes<ShopType>.ChildrenOf(ShopType.Electronics).Should().Equal(ShopType.Phones, ShopType.GamingLaptops, ShopType.PhonesTwo);
        EnumRoutes<ShopType>.ChildrenOf(ShopType.Jobs).Should().Equal(ShopType.Drivers);
        EnumRoutes<ShopType>.ChildrenOf(ShopType.PhoneAccessories).Should().BeEmpty();
        EnumRoutes<ShopType>.ChildrenOf(ShopType.JobsAgain).Should().BeEmpty();
        EnumRoutes<ShopType>.ChildrenOf(ShopType.Unrouted).Should().BeEmpty();
    }

    [Fact]
    public void ChildrenOf_ShouldRefuseAValueThatIsNoMemberOfTheEnum()
    {
        var undefined = () => EnumRoutes<ShopType>.ChildrenOf((ShopType)99);

        undefined.Should().Throw<ArgumentException>().WithMessage("ShopType has no member 99*").Which.ParamName.Should().Be("value");
    }

    [Fact]
    public void SharedValues_ShouldTakeTheFirstDeclaredMembersRoute()
    {
        EnumRoutes<SharedType>.Routes.Should().HaveCount(2);
        EnumRoutes<SharedType>.RouteOf(SharedType.Alias).Should().Be("/first/");
        EnumRoutes<SharedType>.TryFind("/alias/", out _).Should().BeFalse();
        EnumRoutes<SharedType>.TryFind("/second/", out var second).Should().BeTrue();
        second.Should().Be(SharedType.Second);
    }

    [Fact]
    public void AnEnumWithNoRoute_ShouldGiveEmptyMaps()
    {
        EnumRoutes<BareType>.Routes.Should().BeEmpty();
        EnumRoutes<BareType>.Members.Should().BeEmpty();
        EnumRoutes<BareType>.Parents.Should().BeEmpty();
        EnumRoutes<BareType>.Children.Should().BeEmpty();
        EnumRoutes<BareType>.ParentOf(BareType.Only).Should().BeNull();
        EnumRoutes<BareType>.ChildrenOf(BareType.Only).Should().BeEmpty();
        EnumRoutes<BareType>.TryFindDeepest("/only/", out _).Should().BeFalse();
    }

    [Fact]
    public void Routes_ShouldIgnoreTheAttributesOfTheOtherReaders_ARetiredMemberKeepsItsRoute()
    {
        EnumRoutes<MarkedType>.Routes.Should().HaveCount(4);
        EnumRoutes<MarkedType>.RouteOf(MarkedType.Old).Should().Be("/old/");
        EnumRoutes<MarkedType>.RouteOf(MarkedType.Gone).Should().Be("/gone/");
        EnumRoutes<MarkedType>.TryFindDeepest("/old/tashkent/", out var found).Should().BeTrue();
        found.Should().Be(MarkedType.Old);
        EnumRoutes<MarkedType>.ParentOf(MarkedType.Other).Should().BeNull();
    }

    [Fact]
    public void Pattern_ShouldGiveThePatternTheEnumDeclaresAsWritten()
    {
        EnumRoutes<PatternedType>.Pattern.Should().Be("^/[a-z]+/$");
    }

    [Fact]
    public void Pattern_ShouldBeNull_ForAnEnumThatDeclaresNone()
    {
        EnumRoutes<ShopType>.Pattern.Should().BeNull();
        EnumRoutes<BareType>.Pattern.Should().BeNull();
    }

    [Fact]
    public void Pattern_ShouldBeNull_ForAnAttributeThatDeclaresNull()
    {
        EnumRoutes<NullPatternType>.Pattern.Should().BeNull();
        EnumRoutes<NullPatternType>.RouteOf(NullPatternType.Only).Should().Be("/only/");
    }

    [Fact]
    public void Pattern_ShouldCheckNoRoute_ARouteThatBreaksItIsReadAsWritten()
    {
        EnumRoutes<PatternedType>.Routes.Should().BeEquivalentTo(new Dictionary<PatternedType, string>
        {
            [PatternedType.One] = "/one/",
            [PatternedType.Two] = "/Two/Deep",
        });
        EnumRoutes<PatternedType>.TryFind("/Two/Deep", out var found).Should().BeTrue();
        found.Should().Be(PatternedType.Two);
    }

    [Fact]
    public void Pattern_ShouldReadWithoutTheRoutes_ANullRouteDoesNotFailIt()
    {
        EnumRoutes<NullRouteType>.Pattern.Should().BeNull();
    }

    [Fact]
    public void ANullRoute_ShouldFailEveryUse()
    {
        var routes = () => EnumRoutes<NullRouteType>.Routes;
        var find = () => EnumRoutes<NullRouteType>.TryFind("/broken/", out _);
        var routeOf = () => EnumRoutes<NullRouteType>.RouteOf(NullRouteType.Broken);

        routes.Should().Throw<InvalidOperationException>().WithMessage("NullRouteType.Broken has [EnumRoute] with a null route*");
        find.Should().Throw<InvalidOperationException>();
        routeOf.Should().Throw<InvalidOperationException>();
    }
}
