using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the retired members of an append-only enum, their successors and what they stand for now.</summary>
public sealed class EnumRetirementsTests
{
    [AppendOnly]
    private enum ShelfType
    {
        Live,

        [Retired]
        Dropped,

        [RetiredBy(ShelfType.Apples)]
        Fruit,

        [RetiredBy(ShelfType.Apples)]
        [RetiredBy(ShelfType.Pears)]
        [RetiredBy(ShelfType.Apples)]
        Orchard,

        Apples,
        Pears,

        [RetiredBy(ShelfType.Produce)]
        Greens,

        [RetiredBy(ShelfType.Produce)]
        Roots,

        Produce,

        [RetiredBy(ShelfType.Stall)]
        Cart,

        [RetiredBy(ShelfType.Market)]
        Stall,

        Market,

        [RetiredBy(ShelfType.Dropped)]
        Kiosk,

        [RetiredBy(ShelfType.Pong)]
        Ping,

        [RetiredBy(ShelfType.Ping)]
        Pong,

        [RetiredBy(ShelfType.Echo)]
        Call,

        [RetiredBy(ShelfType.Call)]
        [RetiredBy(ShelfType.Live)]
        Echo,

        // Once retired by Restored, which the domain brought back: Restored carries no attribute now.
        [RetiredBy(ShelfType.Restored)]
        Former,

        Restored,
    }

    private enum ForkType
    {
        // Both successors end at Tip: Fork stands for it once.
        [RetiredBy(ForkType.Left)]
        [RetiredBy(ForkType.Right)]
        Fork,

        [RetiredBy(ForkType.Tip)]
        Left,

        [RetiredBy(ForkType.Tip)]
        Right,

        Tip,

        // Retired by itself: it stands for nothing.
        [RetiredBy(ForkType.Self)]
        Self,
    }

    private enum MarkedType
    {
        // Carries the attributes of the other readers beside the retirement ones: they change nothing here.
        [EnumRoute("/live/")]
        [Parent(Old)]
        [MapsFrom(Old)]
        Live,

        [EnumRoute("/old/")]
        [RetiredBy(Live)]
        Old,
    }

    [AppendOnly]
    private enum UndefinedSuccessorType
    {
        [RetiredBy((UndefinedSuccessorType)42)]
        Old,
    }

    [AppendOnly]
    private enum ForeignSuccessorType
    {
        [RetiredBy(ShelfType.Live)]
        Old,
    }

    [Fact]
    public void Live_ShouldBeNotRetired_AndStandForItself()
    {
        EnumRetirements<ShelfType>.IsRetired(ShelfType.Live).Should().BeFalse();
        EnumRetirements<ShelfType>.SuccessorsOf(ShelfType.Live).Should().BeEmpty();
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Live).Should().Equal(ShelfType.Live);
    }

    [Fact]
    public void Dropped_ShouldBeRetired_AndStandForNothing()
    {
        EnumRetirements<ShelfType>.IsRetired(ShelfType.Dropped).Should().BeTrue();
        EnumRetirements<ShelfType>.SuccessorsOf(ShelfType.Dropped).Should().BeEmpty();
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Dropped).Should().BeEmpty();
    }

    [Fact]
    public void SingleSuccessor_ShouldStandForItsSuccessor()
    {
        EnumRetirements<ShelfType>.IsRetired(ShelfType.Fruit).Should().BeTrue();
        EnumRetirements<ShelfType>.SuccessorsOf(ShelfType.Fruit).Should().Equal(ShelfType.Apples);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Fruit).Should().Equal(ShelfType.Apples);
    }

    [Fact]
    public void Split_ShouldListItsSuccessorsAsWritten_AndStandForEachOnceInDeclarationOrder()
    {
        EnumRetirements<ShelfType>.SuccessorsOf(ShelfType.Orchard).Should().Equal(ShelfType.Apples, ShelfType.Pears, ShelfType.Apples);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Orchard).Should().Equal(ShelfType.Apples, ShelfType.Pears);
    }

    [Fact]
    public void Merge_ShouldStandEveryMergedMemberForTheOneSuccessor()
    {
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Greens).Should().Equal(ShelfType.Produce);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Roots).Should().Equal(ShelfType.Produce);
        EnumRetirements<ShelfType>.IsRetired(ShelfType.Produce).Should().BeFalse();
    }

    [Fact]
    public void Chain_ShouldStandForTheLiveMemberAtItsEnd_AndListOnlyTheDirectSuccessor()
    {
        EnumRetirements<ShelfType>.SuccessorsOf(ShelfType.Cart).Should().Equal(ShelfType.Stall);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Cart).Should().Equal(ShelfType.Market);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Stall).Should().Equal(ShelfType.Market);
    }

    [Fact]
    public void ChainEndingInADrop_ShouldStandForNothing()
    {
        EnumRetirements<ShelfType>.IsRetired(ShelfType.Kiosk).Should().BeTrue();
        EnumRetirements<ShelfType>.SuccessorsOf(ShelfType.Kiosk).Should().Equal(ShelfType.Dropped);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Kiosk).Should().BeEmpty();
    }

    [Fact]
    public void Loop_ShouldEndWhereItWouldRepeat()
    {
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Ping).Should().BeEmpty();
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Pong).Should().BeEmpty();
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Call).Should().Equal(ShelfType.Live);
    }

    [Fact]
    public void Fork_ShouldStandForTheLiveEndTwoChainsMeetAt_Once()
    {
        EnumRetirements<ForkType>.SuccessorsOf(ForkType.Fork).Should().Equal(ForkType.Left, ForkType.Right);
        EnumRetirements<ForkType>.CurrentOf(ForkType.Fork).Should().Equal(ForkType.Tip);
    }

    [Fact]
    public void SelfRetired_ShouldKeepItselfAsItsSuccessor_AndStandForNothing()
    {
        EnumRetirements<ForkType>.IsRetired(ForkType.Self).Should().BeTrue();
        EnumRetirements<ForkType>.SuccessorsOf(ForkType.Self).Should().Equal(ForkType.Self);
        EnumRetirements<ForkType>.CurrentOf(ForkType.Self).Should().BeEmpty();
        EnumRetirements<ForkType>.Successors[ForkType.Self].Should().Equal(ForkType.Self);
    }

    [Fact]
    public void Retirements_ShouldIgnoreTheAttributesOfTheOtherReaders()
    {
        EnumRetirements<MarkedType>.Retired.Should().BeEmpty();
        EnumRetirements<MarkedType>.IsRetired(MarkedType.Live).Should().BeFalse();
        EnumRetirements<MarkedType>.CurrentOf(MarkedType.Old).Should().Equal(MarkedType.Live);
    }

    [Fact]
    public void UnretiredMember_ShouldStandForItself_AndItsFormerPredecessorForIt()
    {
        EnumRetirements<ShelfType>.IsRetired(ShelfType.Restored).Should().BeFalse();
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Restored).Should().Equal(ShelfType.Restored);
        EnumRetirements<ShelfType>.CurrentOf(ShelfType.Former).Should().Equal(ShelfType.Restored);
    }

    [Fact]
    public void Maps_ShouldHoldTheDroppedMembers_AndTheSuccessorsAsWritten()
    {
        EnumRetirements<ShelfType>.Retired.Should().BeEquivalentTo([ShelfType.Dropped]);
        EnumRetirements<ShelfType>.Successors.Keys.Should().BeEquivalentTo(
            [ShelfType.Fruit, ShelfType.Orchard, ShelfType.Greens, ShelfType.Roots, ShelfType.Cart, ShelfType.Stall, ShelfType.Kiosk, ShelfType.Ping, ShelfType.Pong, ShelfType.Call, ShelfType.Echo, ShelfType.Former]);
        EnumRetirements<ShelfType>.Successors[ShelfType.Echo].Should().Equal(ShelfType.Call, ShelfType.Live);
    }

    [Fact]
    public void Lookups_ShouldThrow_WhenTheValueIsNoMember()
    {
        var undefined = (ShelfType)99;

        FluentActions.Invoking(() => EnumRetirements<ShelfType>.IsRetired(undefined))
            .Should().Throw<ArgumentException>().WithMessage("*ShelfType*99*").Which.ParamName.Should().Be("value");
        FluentActions.Invoking(() => EnumRetirements<ShelfType>.SuccessorsOf(undefined))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("value");
        FluentActions.Invoking(() => EnumRetirements<ShelfType>.CurrentOf(undefined))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("value");
    }

    [Fact]
    public void Read_ShouldThrow_WhenASuccessorIsNoDefinedMember()
    {
        FluentActions.Invoking(() => EnumRetirements<UndefinedSuccessorType>.IsRetired(UndefinedSuccessorType.Old))
            .Should().Throw<InvalidOperationException>().WithMessage("*UndefinedSuccessorType.Old*[RetiredBy]*42*");
        FluentActions.Invoking(() => EnumRetirements<ForeignSuccessorType>.CurrentOf(ForeignSuccessorType.Old))
            .Should().Throw<InvalidOperationException>().WithMessage("*ForeignSuccessorType.Old*[RetiredBy]*ShelfType value Live*");
    }
}
