using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins which target covers a routed source: its own, else its nearest mapped route ancestor's.</summary>
public sealed class EnumRouteMapTests
{
    private enum PathType
    {
        [EnumRoute("/estate/")]
        Estate,

        [EnumRoute("/estate/flats/")]
        Flats,

        // Unmapped: nests under Flats, which is mapped.
        [EnumRoute("/estate/flats/rent/")]
        FlatsRent,

        // Unmapped: nests under FlatsRent, which nests under the mapped Flats.
        [EnumRoute("/estate/flats/rent/rooms/")]
        Rooms,

        [EnumRoute("/estate/houses/")]
        Houses,

        [EnumRoute("/jobs/")]
        Jobs,

        // Declares the route of Jobs again: both map to Work, which gives the route once.
        [EnumRoute("/jobs/")]
        JobsAgain,

        [EnumRoute("/jobs/drivers/")]
        Drivers,

        // Neither it nor an ancestor is mapped.
        [EnumRoute("/gifts/")]
        Gifts,

        [EnumRoute("/gifts/free/")]
        GiftsFree,

        // Retired by Fresh, which Shop maps: Archive keeps the mapping, Shop gains nothing.
        [EnumRoute("/old/")]
        [RetiredBy(Fresh)]
        Old,

        [EnumRoute("/fresh/")]
        Fresh,

        // Retired with nothing in its place.
        [EnumRoute("/gone/")]
        [Retired]
        Gone,

        // Unmapped, retired by Fresh, which Shop maps: no target of its own, a current one.
        [EnumRoute("/legacy/")]
        [RetiredBy(Fresh)]
        Legacy,

        // Unmapped, retired by Gifts (unmapped) and Houses (mapped): the first current member with a target gives it.
        [EnumRoute("/split/")]
        [RetiredBy(Gifts)]
        [RetiredBy(Houses)]
        Split,

        // Unmapped, retired with nothing in its place.
        [EnumRoute("/lost/")]
        [Retired]
        Lost,

        // Unmapped, retired by Gifts, which no target maps.
        [EnumRoute("/stale/")]
        [RetiredBy(Gifts)]
        Stale,

        // Listed by Work but carries no route: no route to cover.
        Unrouted,

        // Listed by Housing and by Work: Housing, declared first, owns it.
        [EnumRoute("/shared/")]
        Shared,

        // Listed by no target.
        [EnumRoute("/unlisted/")]
        Unlisted,
    }

    private enum SampleCategoryType
    {
        Property,

        [Parent(Property)]
        [MapsFrom(PathType.Flats, PathType.Flats, PathType.Shared)]
        Housing,

        [Parent(Property)]
        [MapsFrom(PathType.Houses)]
        Homes,

        [MapsFrom(PathType.Jobs, PathType.JobsAgain, PathType.Drivers, PathType.Unrouted, PathType.Shared)]
        Work,

        [MapsFrom(PathType.Old, PathType.Gone)]
        Archive,

        [MapsFrom(PathType.Fresh)]
        Shop,

        Plain,
    }

    private enum SelfParentType
    {
        [Parent(Loop)]
        [MapsFrom(RoutedType.Home)]
        Loop,
    }

    private enum RoutedType
    {
        [EnumRoute("/home/")]
        Home,
    }

    private enum ForeignSourceType
    {
        [MapsFrom(SampleCategoryType.Housing)]
        Target,
    }

    [Fact]
    public void TargetOf_ShouldBeTheTargetThatMapsTheSource_ForADirectMapping()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Flats).Should().Be(SampleCategoryType.Housing);
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Houses).Should().Be(SampleCategoryType.Homes);
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Jobs).Should().Be(SampleCategoryType.Work);
    }

    [Fact]
    public void TargetOf_ShouldBeTheTargetOfTheNearestMappedAncestor_ForANestedUnmappedRoute()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.FlatsRent).Should().Be(SampleCategoryType.Housing);
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Rooms).Should().Be(SampleCategoryType.Housing);
    }

    [Fact]
    public void TargetOf_ShouldBeTheOwnTargetBeforeTheAncestors_WhenTheNestedRouteIsMapped()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Drivers).Should().Be(SampleCategoryType.Work);
    }

    [Fact]
    public void TargetOf_ShouldBeNull_WhenNeitherTheSourceNorAnAncestorIsMapped()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Gifts).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.GiftsFree).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Unlisted).Should().BeNull();
    }

    [Fact]
    public void TargetOf_ShouldBeNull_ForAMappedParentRoute_AndForASourceThatCarriesNoRoute()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Estate).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Unrouted).Should().BeNull();
    }

    [Fact]
    public void TargetOf_ShouldBeTheFirstDeclaredTarget_WhenSeveralListTheSource()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Shared).Should().Be(SampleCategoryType.Housing);
    }

    [Fact]
    public void TargetOf_ShouldKeepTheOwnTarget_OfARetiredSourceWithASuccessor()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Old).Should().Be(SampleCategoryType.Archive);
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Fresh).Should().Be(SampleCategoryType.Shop);
    }

    [Fact]
    public void TargetOf_ShouldKeepTheOwnTarget_OfARetiredSourceWithoutASuccessor()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Gone).Should().Be(SampleCategoryType.Archive);
    }

    [Fact]
    public void CurrentTargetOf_ShouldBeTheTargetOf_ForALiveSourceThatIsMapped()
    {
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Flats).Should().Be(SampleCategoryType.Housing);
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Rooms).Should().Be(SampleCategoryType.Housing);
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Fresh).Should().Be(SampleCategoryType.Shop);
    }

    [Fact]
    public void CurrentTargetOf_ShouldKeepTheOwnTarget_OfARetiredSourceThatIsMapped()
    {
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Old).Should().Be(SampleCategoryType.Archive);
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Gone).Should().Be(SampleCategoryType.Archive);
    }

    [Fact]
    public void CurrentTargetOf_ShouldBeTheSuccessorsTarget_OfARetiredSourceThatIsUnmapped()
    {
        EnumRouteMap<PathType, SampleCategoryType>.TargetOf(PathType.Legacy).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Legacy).Should().Be(SampleCategoryType.Shop);
    }

    [Fact]
    public void CurrentTargetOf_ShouldBeTheFirstCurrentMemberTarget_WhenTheRetiredSourceNamesSeveral()
    {
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Split).Should().Be(SampleCategoryType.Homes);
    }

    [Fact]
    public void CurrentTargetOf_ShouldBeNull_WhenARetiredSourceHasNoMappedSuccessor_OrNone()
    {
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Stale).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Lost).Should().BeNull();
    }

    [Fact]
    public void CurrentTargetOf_ShouldBeNull_ForALiveSourceThatIsUnmapped_OrCarriesNoRoute()
    {
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Gifts).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Estate).Should().BeNull();
        EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf(PathType.Unrouted).Should().BeNull();
    }

    [Fact]
    public void SourcesOf_ShouldListTheRoutedSourcesOnceEach_InDeclarationOrder()
    {
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Homes).Should().Equal(PathType.Houses);
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Work).Should().Equal(
            PathType.Jobs, PathType.JobsAgain, PathType.Drivers);
    }

    [Fact]
    public void SourcesOf_ShouldGiveASourceToItsOwnerOnly_AndSkipOneWithNoRoute()
    {
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Housing).Should().Contain(PathType.Shared);
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Work).Should()
            .NotContain(PathType.Shared).And.NotContain(PathType.Unrouted);
    }

    [Fact]
    public void SourcesOf_ShouldGiveAParentItsOwnThenEachChildsInMemberOrder()
    {
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Housing).Should().Equal(PathType.Flats, PathType.Shared);
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Property).Should().Equal(
            PathType.Flats, PathType.Shared, PathType.Houses);
    }

    [Fact]
    public void SourcesOf_ShouldKeepARetiredSource_WithOrWithoutASuccessor()
    {
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Archive).Should().Equal(PathType.Old, PathType.Gone);
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Shop).Should().Equal(PathType.Fresh);
    }

    [Fact]
    public void SourcesOf_ShouldBeEmpty_ForATargetThatMapsNothing()
    {
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Plain).Should().BeEmpty();
    }

    [Fact]
    public void SourcesOf_ShouldEndWhereAParentLoopWouldRepeat()
    {
        EnumRouteMap<RoutedType, SelfParentType>.SourcesOf(SelfParentType.Loop).Should().Equal(RoutedType.Home);
    }

    [Fact]
    public void RoutesOf_ShouldGiveTheRoutesOfTheMappedSources_AsDeclared()
    {
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Homes).Should().Equal("/estate/houses/");
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Housing).Should().Equal("/estate/flats/", "/shared/");
    }

    [Fact]
    public void RoutesOf_ShouldGiveAParentTheRoutesOfItsDescendants()
    {
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Property).Should().Equal(
            "/estate/flats/", "/shared/", "/estate/houses/");
    }

    [Fact]
    public void RoutesOf_ShouldListARouteOnce_WhenSeveralSourcesDeclareIt()
    {
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Work).Should().Equal("/jobs/", "/jobs/drivers/");
    }

    [Fact]
    public void RoutesOf_ShouldSkipARetiredSourceWithASuccessor_AndNotTakeTheSuccessorsRoute()
    {
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Shop).Should().Equal("/fresh/");
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Archive).Should().BeEmpty();
    }

    [Fact]
    public void RoutesOf_ShouldSkipARetiredSourceWithoutASuccessor()
    {
        EnumRouteMap<PathType, SampleCategoryType>.SourcesOf(SampleCategoryType.Archive).Should().Contain(PathType.Gone);
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Archive).Should().NotContain("/gone/");
    }

    [Fact]
    public void RoutesOf_ShouldBeEmpty_ForATargetThatMapsNothing()
    {
        EnumRouteMap<PathType, SampleCategoryType>.RoutesOf(SampleCategoryType.Plain).Should().BeEmpty();
    }

    [Fact]
    public void Lookups_ShouldThrow_WhenTheValueIsNoMember()
    {
        FluentActions.Invoking(() => EnumRouteMap<PathType, SampleCategoryType>.TargetOf((PathType)99))
            .Should().Throw<ArgumentException>().WithMessage("*PathType*99*").Which.ParamName.Should().Be("source");
        FluentActions.Invoking(() => EnumRouteMap<PathType, SampleCategoryType>.CurrentTargetOf((PathType)99))
            .Should().Throw<ArgumentException>().WithMessage("*PathType*99*").Which.ParamName.Should().Be("source");
        FluentActions.Invoking(() => EnumRouteMap<PathType, SampleCategoryType>.SourcesOf((SampleCategoryType)99))
            .Should().Throw<ArgumentException>().WithMessage("*SampleCategoryType*99*").Which.ParamName.Should().Be("target");
        FluentActions.Invoking(() => EnumRouteMap<PathType, SampleCategoryType>.RoutesOf((SampleCategoryType)99))
            .Should().Throw<ArgumentException>().WithMessage("*SampleCategoryType*99*").Which.ParamName.Should().Be("target");
    }

    [Fact]
    public void Read_ShouldThrow_WhenASourceIsNoDefinedMember_OnEveryUse()
    {
        FluentActions.Invoking(() => EnumRouteMap<PathType, ForeignSourceType>.SourcesOf(ForeignSourceType.Target))
            .Should().Throw<InvalidOperationException>().WithMessage("*ForeignSourceType.Target*[MapsFrom]*SampleCategoryType value Housing*");
        FluentActions.Invoking(() => EnumRouteMap<PathType, ForeignSourceType>.TargetOf(PathType.Flats))
            .Should().Throw<InvalidOperationException>().WithMessage("*ForeignSourceType.Target*[MapsFrom]*");
    }

    /// <summary>G2: a member retired by a dropped member resolves through that member's own target.</summary>
    [Fact]
    public void CurrentTargetOf_ShouldFollowTheSuccessorChain_ThroughADroppedMappedMember()
    {
        EnumRouteMap<ChainType, ChainTargetType>.CurrentTargetOf(ChainType.A).Should().Be(ChainTargetType.One);
        EnumRouteMap<ChainType, ChainTargetType>.CurrentTargetOf(ChainType.B).Should().Be(ChainTargetType.One);
        EnumRouteMap<ChainType, ChainTargetType>.TargetOf(ChainType.A).Should().BeNull();
    }

    private enum ChainType
    {
        [EnumRoute("/a/")]
        [RetiredBy(B)]
        A,

        [EnumRoute("/b/")]
        [Retired]
        B,

        [EnumRoute("/c/")]
        C,
    }

    private enum ChainTargetType
    {
        Top,

        [Parent(Top)]
        [MapsFrom(ChainType.B)]
        One,

        [Parent(Top)]
        [MapsFrom(ChainType.C)]
        Two,
    }
}
