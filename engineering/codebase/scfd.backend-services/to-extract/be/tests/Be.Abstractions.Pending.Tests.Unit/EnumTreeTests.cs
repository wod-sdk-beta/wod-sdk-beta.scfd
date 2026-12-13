using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the tree an enum's members declare: parents, children, roots, depths and ancestors.</summary>
public sealed class EnumTreeTests
{
    private enum PlaceType
    {
        World,

        [Parent(World)]
        Asia,

        [Parent(Asia)]
        Uzbekistan,

        [Parent(Uzbekistan)]
        Tashkent,

        [Parent(Asia)]
        Japan,

        // Names a parent declared below it.
        [Parent(Europe)]
        France,

        [Parent(World)]
        Europe,

        Ocean,

        [Parent(Loner)]
        Loner,

        [Parent(Pong)]
        Ping,

        [Parent(Ping)]
        Pong,

        [Parent(Ping)]
        Ball,
    }

    private enum MarkedType
    {
        [EnumRoute("/top/")]
        Top,

        // Carries the attributes of the other readers beside its [Parent]: they change nothing here.
        [EnumRoute("/top/leaf/")]
        [Parent(Top)]
        [Retired]
        Leaf,

        [EnumRoute("/old/")]
        [RetiredBy(Top)]
        Old,

        [MapsFrom(Top)]
        Mapped,
    }

    private enum FlatType
    {
        First,
        Second,
        Third,
    }

    private enum SharedType
    {
        Top,

        [Parent(Top)]
        Child,

        Other,

        // Shares Child's value, so Child's parent stands and this one is never read.
        [Parent(Other)]
        Alias = Child,
    }

    private enum UndefinedParentType
    {
        [Parent((UndefinedParentType)42)]
        Child,
    }

    private enum ForeignParentType
    {
        [Parent(PlaceType.World)]
        Child,
    }

    private enum TextParentType
    {
        [Parent("World")]
        Child,
    }

    [Fact]
    public void Root_ShouldHaveNoParent_NoAncestors_AndDepthZero()
    {
        EnumTree<PlaceType>.ParentOf(PlaceType.World).Should().BeNull();
        EnumTree<PlaceType>.AncestorsOf(PlaceType.World).Should().BeEmpty();
        EnumTree<PlaceType>.DepthOf(PlaceType.World).Should().Be(0);
    }

    [Fact]
    public void NestedMember_ShouldHaveItsParent_AndItsAncestorsNearestFirst()
    {
        EnumTree<PlaceType>.ParentOf(PlaceType.Tashkent).Should().Be(PlaceType.Uzbekistan);
        EnumTree<PlaceType>.AncestorsOf(PlaceType.Tashkent).Should().Equal(PlaceType.Uzbekistan, PlaceType.Asia, PlaceType.World);
        EnumTree<PlaceType>.DepthOf(PlaceType.Tashkent).Should().Be(3);
        EnumTree<PlaceType>.DepthOf(PlaceType.Asia).Should().Be(1);
    }

    [Fact]
    public void ChildrenOf_ShouldListTheDirectChildrenInDeclarationOrder()
    {
        EnumTree<PlaceType>.ChildrenOf(PlaceType.World).Should().Equal(PlaceType.Asia, PlaceType.Europe);
        EnumTree<PlaceType>.ChildrenOf(PlaceType.Asia).Should().Equal(PlaceType.Uzbekistan, PlaceType.Japan);
        EnumTree<PlaceType>.ChildrenOf(PlaceType.Tashkent).Should().BeEmpty();
    }

    [Fact]
    public void ParentDeclaredBelow_ShouldResolve()
    {
        EnumTree<PlaceType>.ParentOf(PlaceType.France).Should().Be(PlaceType.Europe);
        EnumTree<PlaceType>.ChildrenOf(PlaceType.Europe).Should().Equal(PlaceType.France);
        EnumTree<PlaceType>.AncestorsOf(PlaceType.France).Should().Equal(PlaceType.Europe, PlaceType.World);
    }

    [Fact]
    public void IsLeaf_ShouldBeTrue_OnlyForAMemberNoneNamesAsParent()
    {
        EnumTree<PlaceType>.IsLeaf(PlaceType.Tashkent).Should().BeTrue();
        EnumTree<PlaceType>.IsLeaf(PlaceType.Ocean).Should().BeTrue();
        EnumTree<PlaceType>.IsLeaf(PlaceType.World).Should().BeFalse();
        EnumTree<PlaceType>.IsLeaf(PlaceType.Asia).Should().BeFalse();
    }

    [Fact]
    public void Roots_ShouldHoldTheMembersWithNoParent_InDeclarationOrder()
    {
        EnumTree<PlaceType>.Roots.Should().Equal(PlaceType.World, PlaceType.Ocean);
    }

    [Fact]
    public void SelfParent_ShouldBeKeptAsDeclared_AndEndTheWalkUpAtOnce()
    {
        EnumTree<PlaceType>.ParentOf(PlaceType.Loner).Should().Be(PlaceType.Loner);
        EnumTree<PlaceType>.ChildrenOf(PlaceType.Loner).Should().Equal(PlaceType.Loner);
        EnumTree<PlaceType>.IsLeaf(PlaceType.Loner).Should().BeFalse();
        EnumTree<PlaceType>.AncestorsOf(PlaceType.Loner).Should().BeEmpty();
        EnumTree<PlaceType>.DepthOf(PlaceType.Loner).Should().Be(0);
    }

    [Fact]
    public void Loop_ShouldEndTheWalkUpWhereItWouldRepeat()
    {
        EnumTree<PlaceType>.AncestorsOf(PlaceType.Ping).Should().Equal(PlaceType.Pong);
        EnumTree<PlaceType>.AncestorsOf(PlaceType.Pong).Should().Equal(PlaceType.Ping);
        EnumTree<PlaceType>.AncestorsOf(PlaceType.Ball).Should().Equal(PlaceType.Ping, PlaceType.Pong);
        EnumTree<PlaceType>.DepthOf(PlaceType.Ball).Should().Be(2);
        EnumTree<PlaceType>.ChildrenOf(PlaceType.Ping).Should().Equal(PlaceType.Pong, PlaceType.Ball);
    }

    [Fact]
    public void Maps_ShouldHoldTheDeclaredParents_AndTheChildrenOfEveryMember()
    {
        EnumTree<PlaceType>.Parents.Keys.Should().BeEquivalentTo(
            [PlaceType.Asia, PlaceType.Uzbekistan, PlaceType.Tashkent, PlaceType.Japan, PlaceType.France, PlaceType.Europe, PlaceType.Loner, PlaceType.Ping, PlaceType.Pong, PlaceType.Ball]);
        EnumTree<PlaceType>.Parents[PlaceType.Tashkent].Should().Be(PlaceType.Uzbekistan);
        EnumTree<PlaceType>.Children.Keys.Should().BeEquivalentTo(Enum.GetValues<PlaceType>());
        EnumTree<PlaceType>.Children[PlaceType.Ocean].Should().BeEmpty();
    }

    [Fact]
    public void EnumWithNoParent_ShouldBeAllRootsAndLeaves()
    {
        EnumTree<FlatType>.Roots.Should().Equal(FlatType.First, FlatType.Second, FlatType.Third);
        EnumTree<FlatType>.Parents.Should().BeEmpty();
        EnumTree<FlatType>.IsLeaf(FlatType.Second).Should().BeTrue();
        EnumTree<FlatType>.DepthOf(FlatType.Third).Should().Be(0);
    }

    [Fact]
    public void Tree_ShouldIgnoreTheAttributesOfTheOtherReaders()
    {
        EnumTree<MarkedType>.Parents.Should().BeEquivalentTo(new Dictionary<MarkedType, MarkedType> { [MarkedType.Leaf] = MarkedType.Top });
        EnumTree<MarkedType>.Roots.Should().Equal(MarkedType.Top, MarkedType.Old, MarkedType.Mapped);
        EnumTree<MarkedType>.ParentOf(MarkedType.Old).Should().BeNull();
    }

    [Fact]
    public void SharedValue_ShouldKeepTheFirstDeclaredMembersParent()
    {
        EnumTree<SharedType>.ParentOf(SharedType.Child).Should().Be(SharedType.Top);
        EnumTree<SharedType>.ChildrenOf(SharedType.Top).Should().Equal(SharedType.Child);
        EnumTree<SharedType>.ChildrenOf(SharedType.Other).Should().BeEmpty();
    }

    [Fact]
    public void Lookups_ShouldThrow_WhenTheValueIsNoMember()
    {
        var undefined = (PlaceType)99;

        FluentActions.Invoking(() => EnumTree<PlaceType>.ParentOf(undefined))
            .Should().Throw<ArgumentException>().WithMessage("*PlaceType*99*").Which.ParamName.Should().Be("value");
        FluentActions.Invoking(() => EnumTree<PlaceType>.ChildrenOf(undefined))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("value");
        FluentActions.Invoking(() => EnumTree<PlaceType>.IsLeaf(undefined))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("value");
        FluentActions.Invoking(() => EnumTree<PlaceType>.DepthOf(undefined))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("value");
        FluentActions.Invoking(() => EnumTree<PlaceType>.AncestorsOf(undefined))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("value");
    }

    [Fact]
    public void Read_ShouldThrow_WhenAParentIsNoDefinedMember_OnEveryUse()
    {
        FluentActions.Invoking(() => EnumTree<UndefinedParentType>.ParentOf(UndefinedParentType.Child))
            .Should().Throw<InvalidOperationException>().WithMessage("*UndefinedParentType.Child*[Parent]*42*");
        FluentActions.Invoking(() => EnumTree<UndefinedParentType>.Roots)
            .Should().Throw<InvalidOperationException>().WithMessage("*UndefinedParentType.Child*[Parent]*42*");
        FluentActions.Invoking(() => EnumTree<ForeignParentType>.Parents)
            .Should().Throw<InvalidOperationException>().WithMessage("*ForeignParentType.Child*[Parent]*PlaceType value World*");
        FluentActions.Invoking(() => EnumTree<TextParentType>.Children)
            .Should().Throw<InvalidOperationException>().WithMessage("*TextParentType.Child*[Parent]*'World'*");
    }
}
