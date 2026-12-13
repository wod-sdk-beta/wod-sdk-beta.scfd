using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumRouteMapChecks"/> on a passing and a broken route map.</summary>
public sealed class EnumRouteMapChecksTests
{
    private const string RoutePattern = "^/([a-z0-9_-]+/)+\\z";
    private const string RoutePatternName = "SampleRouteConstants.RoutePattern";
    private static readonly EnumMapWording Wording = new("external", "internal", "category");
    private static readonly Type[] SourceAttributes = [typeof(EnumRouteAttribute), typeof(RetiredAttribute), typeof(RetiredByAttribute)];
    private static readonly Type[] TargetAttributes = [typeof(ParentAttribute), typeof(MapsFromAttribute)];

    [Fact]
    public void TheRouteMapRules_ShouldPass_ASourceWhoseDeclarationsAreWholeAndConsistent()
    {
        CategoryFailures<PetExternalType, PetInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void TheRouteMapRules_ShouldPass_AChildlessTopThatCarriesItsOwnExternals()
    {
        CategoryFailures<PetExternalType, ChildlessTopInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void MappedSourcesNotNested_ShouldFail_WhenAMappedExternalNestsUnderAnotherMappedExternal()
    {
        ShouldFailOnce(EnumRouteMapChecks.MappedSourcesNotNested<PetExternalType, NestedInternalType>(), "Puppies", "Dogs");
    }

    [Fact]
    public void LiveSourceLeavesCollected_ShouldFail_WhenAnExternalLeafIsCoveredByNoMappedExternal()
    {
        ShouldFailOnce(EnumRouteMapChecks.LiveSourceLeavesCollected<PetExternalType, UncoveredInternalType>(Wording), "Cats");
    }

    [Fact]
    public void LiveSourceLeavesCollected_ShouldPass_ALeafCoveredByAMappedExternalAboveIt()
    {
        CategoryFailures<PetExternalType, CoveredAboveInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void LiveSourceLeavesCollected_ShouldFail_WhenALeafRetiredWithNoSuccessorIsCoveredByNoMappedExternal()
    {
        ShouldFailAlone(CategoryFailures<DroppedPetExternalType, DroppedUncoveredInternalType>(), "Cats", "dropped", "[MapsFrom]");
    }

    [Fact]
    public void LiveSourceLeavesCollected_ShouldPass_ALeafRetiredWithNoSuccessorThatAMappedExternalStillCovers()
    {
        CategoryFailures<DroppedPetExternalType, DroppedCoveredInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void LiveSourceLeavesCollected_ShouldPass_ALeafRetiredWithASuccessorThatNoMappedExternalCovers()
    {
        CategoryFailures<SuccessorPetExternalType, SuccessorUncoveredInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void Mappings_ShouldNotNestOneMappedSourceUnderAnother_ShouldFailNamingTheRule_OnABrokenRegistration()
    {
        var check = new NestedConformance().Mappings_ShouldNotNestOneMappedSourceUnderAnother;

        check.Should().Throw<XunitException>().WithMessage("MappingSourceNotNested fails 1 time(s):*Puppies*Dogs*");
    }

    [Fact]
    public void TargetMembers_ShouldCarryNoSourceAttributes_ShouldFailNamingTheRule_OnABrokenRegistration()
    {
        var check = new RoutedInternalConformance().TargetMembers_ShouldCarryNoSourceAttributes;

        check.Should().Throw<XunitException>().WithMessage("TargetAttributePlaced fails 1 time(s):*RoutedInternalType.Estate*");
    }

    /// <summary>G1: a live leaf whose only mapped route above it is retired is never collected, though it classifies.</summary>
    [Fact]
    public void LiveSourceLeavesCollected_ShouldFail_ALiveLeafUnderARetiredMappedAncestor()
    {
        ShouldFailOnce(EnumRouteMapChecks.LiveSourceLeavesCollected<RetiredAncestorExternalType, RetiredAncestorInternalType>(Wording), "Dogs", "Animals", "retired");
        EnumRouteMapChecks.SourceLeavesClassified<RetiredAncestorExternalType, RetiredAncestorInternalType>(Wording).Should().BeEmpty();
    }

    /// <summary>G2: a leaf retired by a dropped member classifies through that member's own mapping.</summary>
    [Fact]
    public void SourceLeavesClassified_ShouldPass_ALeafRetiredByADroppedMappedMember()
    {
        CategoryFailures<ChainExternalType, ChainInternalType>().Should().BeEmpty();
    }

    /// <summary>G2: a retired leaf whose successor chain maps nothing classifies nowhere.</summary>
    [Fact]
    public void SourceLeavesClassified_ShouldFail_ARetiredLeafWhoseChainMapsNothing()
    {
        var failures = EnumRouteMapChecks.SourceLeavesClassified<UnmappedChainExternalType, UnmappedChainInternalType>(Wording);

        failures.Should().HaveCount(2);
        failures.Should().Contain(failure => failure.Contains("leaf A,") && failure.Contains("successors"));
        failures.Should().Contain(failure => failure.Contains("dropped external leaf B,"));
    }

    private static IReadOnlyList<string> CategoryFailures<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        return
        [
            .. EnumRouteChecks.RoutesDeclared<TExternal>("external category"),
            .. EnumRouteChecks.PatternIs<TExternal>(RoutePattern, RoutePatternName, "external category"),
            .. EnumMapChecks.MappedOnLeavesOnly<TExternal, TInternal>(Wording),
            .. EnumRouteMapChecks.MappedSourcesNotNested<TExternal, TInternal>(),
            .. EnumRouteMapChecks.LiveSourceLeavesCollected<TExternal, TInternal>(Wording),
            .. EnumRouteMapChecks.SourceLeavesClassified<TExternal, TInternal>(Wording),
            .. EnumTreeChecks.DepthAtMost<TInternal>(2, "internal"),
            .. EnumMemberChecks.AttributesAbsent<TExternal>("external", TargetAttributes),
            .. EnumMemberChecks.AttributesAbsent<TInternal>("internal", SourceAttributes),
            .. EnumMemberChecks.ValuesDistinct<TExternal>(),
            .. EnumMemberChecks.ValuesDistinct<TInternal>(),
        ];
    }

    private static void ShouldFailAlone(IReadOnlyList<string> failures, params string[] named)
    {
        failures.Should().ContainSingle();

        ShouldFailOnce(failures, named);
    }

    private static void ShouldFailOnce(IReadOnlyList<string> failures, params string[] named)
    {
        failures.Should().ContainSingle().Which.Should().ContainAll(named);
    }

    [EnumRoutePattern(RoutePattern)]
    public enum PetExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/animals/")]
        Animals = 1,

        [EnumDisplayName("Dogs")]
        [EnumRoute("/animals/dogs/")]
        Dogs,

        [EnumDisplayName("Puppies")]
        [EnumRoute("/animals/dogs/puppies/")]
        Puppies,

        [EnumDisplayName("Cats")]
        [EnumRoute("/animals/cats/")]
        Cats,

        [EnumDisplayName("Food")]
        [EnumRoute("/food/")]
        Food,

        [EnumDisplayName("Toys")]
        [EnumRoute("/toys/")]
        Toys,

        [EnumDisplayName("Gifts")]
        [EnumRoute("/gifts/")]
        Gifts,
    }

    public enum PetInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum NestedInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Dogs, PetExternalType.Cats, PetExternalType.Puppies)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UncoveredInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Dogs)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum CoveredAboveInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Animals)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    [EnumRoutePattern(RoutePattern)]
    public enum DroppedPetExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/animals/")]
        Animals = 1,

        [EnumDisplayName("Dogs")]
        [EnumRoute("/animals/dogs/")]
        Dogs,

        [EnumDisplayName("Cats")]
        [EnumRoute("/animals/cats/")]
        [Retired]
        Cats,

        [EnumDisplayName("Food")]
        [EnumRoute("/food/")]
        Food,
    }

    public enum DroppedUncoveredInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(DroppedPetExternalType.Dogs)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(DroppedPetExternalType.Food)]
        Goods,
    }

    public enum DroppedCoveredInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(DroppedPetExternalType.Dogs, DroppedPetExternalType.Cats)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(DroppedPetExternalType.Food)]
        Goods,
    }

    [EnumRoutePattern(RoutePattern)]
    public enum SuccessorPetExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/animals/")]
        Animals = 1,

        [EnumDisplayName("Dogs")]
        [EnumRoute("/animals/dogs/")]
        Dogs,

        [EnumDisplayName("Cats")]
        [EnumRoute("/animals/cats/")]
        [RetiredBy(SuccessorPetExternalType.Dogs)]
        Cats,

        [EnumDisplayName("Food")]
        [EnumRoute("/food/")]
        Food,
    }

    public enum SuccessorUncoveredInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(SuccessorPetExternalType.Dogs)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(SuccessorPetExternalType.Food)]
        Goods,
    }

    public enum ChildlessTopInternalType
    {
        [EnumDisplayName("Store")]
        [MapsFrom(PetExternalType.Animals, PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Store = 1,
    }

    public enum RoutedInternalType
    {
        [EnumDisplayName("Estate")]
        [EnumRoute("/nedvizhimost/")]
        Estate = 1,
    }

    // Not public, so xUnit does not run their inherited facts; the tests above call one fact each.
    private sealed class NestedConformance : SampleRouteMapConformance<PetExternalType, NestedInternalType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-size-members.txt");
    }

    private sealed class RoutedInternalConformance : SampleRouteMapConformance<PetExternalType, RoutedInternalType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-size-members.txt");
    }

    /// <summary>A retired parent route over a live leaf.</summary>
    [EnumRoutePattern(RoutePattern)]
    public enum RetiredAncestorExternalType
    {
        /// <summary>Retired, and mapped.</summary>
        [EnumRoute("/animals/")]
        [Retired]
        Animals = 1,

        /// <summary>Live, under the retired parent.</summary>
        [EnumRoute("/animals/dogs/")]
        Dogs,

        /// <summary>Live, and mapped.</summary>
        [EnumRoute("/food/")]
        Food,
    }

    /// <summary>Maps the retired parent and food.</summary>
    public enum RetiredAncestorInternalType
    {
        /// <summary>Top.</summary>
        Store = 1,

        /// <summary>Maps the retired parent.</summary>
        [Parent(Store)]
        [MapsFrom(RetiredAncestorExternalType.Animals)]
        Pets,

        /// <summary>Maps food.</summary>
        [Parent(Store)]
        [MapsFrom(RetiredAncestorExternalType.Food)]
        Goods,
    }

    /// <summary>A leaf retired by a dropped member, which is mapped.</summary>
    [EnumRoutePattern(RoutePattern)]
    public enum ChainExternalType
    {
        /// <summary>Retired by B.</summary>
        [EnumRoute("/a/")]
        [RetiredBy(B)]
        A = 1,

        /// <summary>Dropped, and mapped.</summary>
        [EnumRoute("/b/")]
        [Retired]
        B,

        /// <summary>Live, and mapped.</summary>
        [EnumRoute("/c/")]
        C,
    }

    /// <summary>Maps B and C.</summary>
    public enum ChainInternalType
    {
        /// <summary>Top.</summary>
        Top = 1,

        /// <summary>Maps the dropped B.</summary>
        [Parent(Top)]
        [MapsFrom(ChainExternalType.B)]
        One,

        /// <summary>Maps C.</summary>
        [Parent(Top)]
        [MapsFrom(ChainExternalType.C)]
        Two,
    }

    /// <summary>A leaf retired by a dropped member that nothing maps.</summary>
    [EnumRoutePattern(RoutePattern)]
    public enum UnmappedChainExternalType
    {
        /// <summary>Retired by B.</summary>
        [EnumRoute("/a/")]
        [RetiredBy(B)]
        A = 1,

        /// <summary>Dropped, unmapped.</summary>
        [EnumRoute("/b/")]
        [Retired]
        B,

        /// <summary>Live, and mapped.</summary>
        [EnumRoute("/c/")]
        C,
    }

    /// <summary>Maps C only.</summary>
    public enum UnmappedChainInternalType
    {
        /// <summary>Top.</summary>
        Top = 1,

        /// <summary>Maps C.</summary>
        [Parent(Top)]
        [MapsFrom(UnmappedChainExternalType.C)]
        Two,
    }

    /// <summary>Supplies the sample values to the route map conformance whose facts the tests call one by one.</summary>
    private abstract class SampleRouteMapConformance<TSource, TTarget> : EnumRouteMapConformance<TSource, TTarget>
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        /// <inheritdoc />
        protected override string RoutePattern => EnumRouteMapChecksTests.RoutePattern;

        /// <inheritdoc />
        protected override string RoutePatternName => EnumRouteMapChecksTests.RoutePatternName;

        /// <inheritdoc />
        protected override int MaxTargetLevels => 2;

        /// <inheritdoc />
        protected override EnumMapWording Wording => EnumRouteMapChecksTests.Wording;

        /// <inheritdoc />
        protected override IReadOnlyList<Type> SourceAttributes => EnumRouteMapChecksTests.SourceAttributes;

        /// <inheritdoc />
        protected override IReadOnlyList<Type> TargetAttributes => EnumRouteMapChecksTests.TargetAttributes;
    }
}
