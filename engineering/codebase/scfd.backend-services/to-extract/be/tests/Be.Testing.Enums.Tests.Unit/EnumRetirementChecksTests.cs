using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumRetirementChecks"/> on a passing and a broken declaration.</summary>
public sealed class EnumRetirementChecksTests
{
    [Fact]
    public void RetiredOnce_AndSuccessorsValid_ShouldPass_TheSampleSizes()
    {
        EnumRetirementChecks.RetiredOnce<SampleSizeType>().Should().BeEmpty();
        EnumRetirementChecks.SuccessorsValid<SampleSizeType>().Should().BeEmpty();
    }

    [Fact]
    public void RetiredOnce_ShouldFail_WhenAMemberCarriesBothRetiredAndRetiredBy()
    {
        EnumRetirementChecks.RetiredOnce<DoublyRetiredType>().Should().ContainSingle()
            .Which.Should().ContainAll("DoublyRetiredType.Dogs", "[Retired]", "[RetiredBy]");
    }

    [Fact]
    public void SuccessorsValid_ShouldFail_WhenAMemberIsRetiredByItself()
    {
        EnumRetirementChecks.SuccessorsValid<SelfSuccessorType>().Should().ContainSingle()
            .Which.Should().ContainAll("Dogs", "itself", "[RetiredBy]");
    }

    [Fact]
    public void SuccessorsValid_ShouldFail_WhenASuccessorChainLoops()
    {
        EnumRetirementChecks.SuccessorsValid<LoopSuccessorType>().Should().ContainSingle()
            .Which.Should().ContainAll("Dogs", "Cats", "loop", "[RetiredBy]");
    }

    [Fact]
    public void SuccessorsValid_ShouldPass_AChainThatEndsAtALiveMember_AndASplit()
    {
        EnumRetirementChecks.SuccessorsValid<ChainSuccessorType>().Should().BeEmpty();
        EnumRetirementChecks.RetiredOnce<ChainSuccessorType>().Should().BeEmpty();
    }

    [Fact]
    public void SuccessorsValid_ShouldFail_WhenASuccessorIsNoDefinedMember()
    {
        EnumRetirementChecks.SuccessorsValid<UndefinedSuccessorType>().Should().ContainSingle()
            .Which.Should().Match("*UndefinedSuccessorType.Old*[RetiredBy]*42*");
    }

    [Fact]
    public void Retirements_ShouldNameValidSuccessors_ShouldFailNamingTheRule_WhenASuccessorChainLoops()
    {
        var check = new LoopSuccessorConformance().Retirements_ShouldNameValidSuccessors;

        check.Should().Throw<XunitException>().WithMessage("SuccessorValid fails 1 time(s):*Dogs*Cats*");
    }

    [Fact]
    public void Retirements_ShouldRetireAMemberOnce_ShouldFailNamingTheRule_WhenAMemberIsRetiredTwice()
    {
        var check = new DoublyRetiredConformance().Retirements_ShouldRetireAMemberOnce;

        check.Should().Throw<XunitException>().WithMessage("RetiredOnce fails 1 time(s):*Dogs*");
    }

    [AppendOnly]
    public enum DoublyRetiredType
    {
        Animals = 1,

        [Retired]
        [RetiredBy(DoublyRetiredType.Animals)]
        Dogs,
    }

    [AppendOnly]
    public enum SelfSuccessorType
    {
        Animals = 1,

        [RetiredBy(SelfSuccessorType.Dogs)]
        Dogs,
    }

    [AppendOnly]
    public enum LoopSuccessorType
    {
        Animals = 1,

        [RetiredBy(LoopSuccessorType.Cats)]
        Dogs,

        [RetiredBy(LoopSuccessorType.Dogs)]
        Cats,
    }

    [AppendOnly]
    public enum ChainSuccessorType
    {
        [RetiredBy(ChainSuccessorType.Dogs)]
        [RetiredBy(ChainSuccessorType.Cats)]
        Animals = 1,

        [RetiredBy(ChainSuccessorType.Puppies)]
        Dogs,

        Puppies,

        Cats,
    }

    [AppendOnly]
    public enum UndefinedSuccessorType
    {
        [RetiredBy((UndefinedSuccessorType)42)]
        Old = 1,
    }

    // Not public, so xUnit does not run their inherited facts; the tests above call one fact each.
    private sealed class LoopSuccessorConformance : AppendOnlyEnumConformance<LoopSuccessorType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-size-members.txt");
    }

    private sealed class DoublyRetiredConformance : AppendOnlyEnumConformance<DoublyRetiredType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-size-members.txt");
    }
}
