using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using Xunit.Sdk;

namespace Eca.Testing.Tests.Unit.ContentSourceCategories;

/// <summary>Tests the values ECA's category conformance supplies: its route format, two levels and its wording.</summary>
public sealed class ContentSourceCategoryConformanceTests
{
    /// <summary>An external enum with another route pattern fails, naming ECA's constant.</summary>
    [Fact]
    public void SourceRoutePattern_ShouldFail_AnotherPatternThanEcas()
    {
        var check = new LoosePatternConformance().SourceRoutePattern_ShouldBeTheExpectedFormat;

        check.Should().Throw<XunitException>()
            .WithMessage("SourceRoutePatternExpected fails 1 time(s):*external category enum LoosePatternExternalType*ContentSourceCategoryConstants.RoutePattern*");
    }

    /// <summary>An internal tree three levels deep fails: ECA's tree has two.</summary>
    [Fact]
    public void TargetTree_ShouldFail_AThirdLevel()
    {
        var check = new DeepConformance().TargetTree_ShouldStayWithinItsLevels;

        check.Should().Throw<XunitException>().WithMessage("TargetDepth fails 1 time(s):*Fruit*Fresh*Produce*internal tree has at most 2 levels*");
    }

    /// <summary>A route on an internal member fails: routes are external only.</summary>
    [Fact]
    public void TargetMembers_ShouldFail_ARouteOnAnInternalMember()
    {
        var check = new RoutedInternalConformance().TargetMembers_ShouldCarryNoSourceAttributes;

        check.Should().Throw<XunitException>().WithMessage("TargetAttributePlaced fails 1 time(s):*RoutedInternalType.Estate is a member of the internal enum: remove [EnumRoute]*");
    }

    /// <summary>G4: two external members that share a snake_case name fail.</summary>
    [Fact]
    public void Members_ShouldFail_TwoExternalMembersThatShareASnakeCaseName()
    {
        var check = new CollidingConformance().Members_ShouldHaveSnakeCaseNamesOfTheirOwn;

        check.Should().Throw<XunitException>().WithMessage("MemberSnakeCaseNameDistinct fails 1 time(s):*TVStand, TvStand*tv_stand*");
    }

    /// <summary>Declares a pattern that loosens ECA's.</summary>
    [EnumRoutePattern("^/.*$")]
    public enum LoosePatternExternalType
    {
        /// <summary>A route ECA's format refuses.</summary>
        [EnumDisplayName("Animals")]
        [EnumRoute("/Animals/")]
        Animals = 1,
    }

    /// <summary>Maps the loose external enum.</summary>
    public enum LoosePatternInternalType
    {
        /// <summary>Top.</summary>
        [EnumDisplayName("Store")]
        Store = 1,

        /// <summary>Leaf.</summary>
        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(LoosePatternExternalType.Animals)]
        Pets,
    }

    /// <summary>Holds a leaf three levels deep.</summary>
    public enum DeepInternalType
    {
        /// <summary>Top.</summary>
        Produce = 1,

        /// <summary>Second level.</summary>
        [Parent(Produce)]
        Fresh,

        /// <summary>Third level.</summary>
        [Parent(Fresh)]
        [MapsFrom(SampleExternalCategoryType.Fruit)]
        Fruit,

        /// <summary>Second level.</summary>
        [Parent(Produce)]
        [MapsFrom(SampleExternalCategoryType.Vegetables)]
        Vegetables,
    }

    /// <summary>Holds an internal member with a route.</summary>
    public enum RoutedInternalType
    {
        /// <summary>Carries a route.</summary>
        [EnumRoute("/estate/")]
        Estate = 1,
    }

    /// <summary>Holds two members whose names share one snake_case name.</summary>
    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    public enum CollidingExternalType
    {
        /// <summary>Reads tv_stand.</summary>
        [EnumRoute("/tv-stand/")]
        TVStand = 1,

        /// <summary>Reads tv_stand too.</summary>
        [EnumRoute("/tv-stands/")]
        TvStand,
    }

    /// <summary>Not public, so xUnit runs none of its facts; each test calls one.</summary>
    private sealed class LoosePatternConformance : ContentSourceCategoryConformance<LoosePatternExternalType, LoosePatternInternalType>
    {
        /// <inheritdoc />
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
    }

    /// <summary>Not public, so xUnit runs none of its facts; each test calls one.</summary>
    private sealed class DeepConformance : ContentSourceCategoryConformance<SampleExternalCategoryType, DeepInternalType>
    {
        /// <inheritdoc />
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
    }

    /// <summary>Not public, so xUnit runs none of its facts; each test calls one.</summary>
    private sealed class RoutedInternalConformance : ContentSourceCategoryConformance<SampleExternalCategoryType, RoutedInternalType>
    {
        /// <inheritdoc />
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
    }

    /// <summary>Not public, so xUnit runs none of its facts; each test calls one.</summary>
    private sealed class CollidingConformance : ContentSourceCategoryConformance<CollidingExternalType, SampleInternalCategoryType>
    {
        /// <inheritdoc />
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
    }
}
