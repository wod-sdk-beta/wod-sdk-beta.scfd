using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Eca.Testing.Tests.Unit;

/// <summary>Pins the category rules of <see cref="ContentSourceCategoryChecks"/>, one broken declaration each.</summary>
public sealed class ContentSourceCategoryChecksTests
{
    [Fact]
    public void TheCategoryRules_ShouldPass_ASourceWhoseDeclarationsAreWholeAndConsistent()
    {
        CategoryFailures<PetExternalType, PetInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void TheCategoryRules_ShouldPass_AChildlessTopThatCarriesItsOwnExternals()
    {
        CategoryFailures<PetExternalType, ChildlessTopInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void ExternalRoutesDeclared_ShouldFail_WhenAnExternalMemberCarriesNoRoute()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.ExternalRoutesDeclared<UnroutedExternalType>(), "Animals", "[EnumRoute(");
    }

    [Fact]
    public void ExternalRoutePatternIsEcas_ShouldFail_WhenTheExternalEnumDeclaresNoRoutePattern()
    {
        var failures = CategoryFailures<UnpatternedExternalType, UnpatternedInternalType>();

        ShouldFailAlone(failures, "UnpatternedExternalType", "[EnumRoutePattern(", "declares no route pattern");
    }

    [Fact]
    public void ExternalRoutePatternIsEcas_ShouldFail_WhenTheDeclaredPatternLoosensEcasFormat()
    {
        var failures = CategoryFailures<LoosePatternExternalType, LoosePatternInternalType>();

        ShouldFailAlone(failures, "LoosePatternExternalType", "'^/.*$'", "ContentSourceCategoryConstants.RoutePattern");
    }

    [Fact]
    public void ExternalRoutePatternIsEcas_ShouldFail_WhenTheDeclaredPatternNarrowsEcasFormat_WhileTheRoutesAreHeldToTheEnumsOwn()
    {
        ShouldFailAlone(CategoryFailures<StrictPatternExternalType, StrictPatternInternalType>(), "StrictPatternExternalType", "'^/[a-z]+/$'");
        ShouldFailOnce(EnumRouteChecks.RoutesMatchPattern<StrictPatternExternalType>(), "PetFood", "'/pet-food/'", "^/[a-z]+/$");
    }

    [Fact]
    public void ExternalRoutePatternIsEcas_ShouldPass_TheEnumWhosePatternIsEcasFormat()
    {
        ContentSourceCategoryChecks.ExternalRoutePatternIsEcas<PetExternalType>().Should().BeEmpty();
    }

    [Fact]
    public void MappingOnLeavesOnly_ShouldFail_WhenAParentCarriesMapsFrom()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.MappingOnLeavesOnly<PetExternalType, ParentMapsInternalType>(), "Store", "children", "[MapsFrom]");
    }

    [Fact]
    public void MappingOnLeavesOnly_ShouldFail_WhenALeafCarriesNoMapsFrom()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.MappingOnLeavesOnly<PetExternalType, UnmappedLeafInternalType>(), "Playthings", "leaf");
    }

    [Fact]
    public void MappingOnLeavesOnly_ShouldFail_WhenALeafNamesNoExternalCategory()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.MappingOnLeavesOnly<PetExternalType, EmptyListInternalType>(), "Goods", "leaf");
    }

    [Fact]
    public void MappedExternalsNotNested_ShouldFail_WhenAMappedExternalNestsUnderAnotherMappedExternal()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.MappedExternalsNotNested<PetExternalType, NestedInternalType>(), "Puppies", "Dogs");
    }

    [Fact]
    public void ExternalLeavesCovered_ShouldFail_WhenAnExternalLeafIsCoveredByNoMappedExternal()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.ExternalLeavesCovered<PetExternalType, UncoveredInternalType>(), "Cats");
    }

    [Fact]
    public void ExternalLeavesCovered_ShouldPass_ALeafCoveredByAMappedExternalAboveIt()
    {
        CategoryFailures<PetExternalType, CoveredAboveInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void ExternalLeavesCovered_ShouldFail_WhenALeafRetiredWithNoSuccessorIsCoveredByNoMappedExternal()
    {
        ShouldFailAlone(CategoryFailures<DroppedPetExternalType, DroppedUncoveredInternalType>(), "Cats", "dropped", "[MapsFrom]");
    }

    [Fact]
    public void ExternalLeavesCovered_ShouldPass_ALeafRetiredWithNoSuccessorThatAMappedExternalStillCovers()
    {
        CategoryFailures<DroppedPetExternalType, DroppedCoveredInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void ExternalLeavesCovered_ShouldPass_ALeafRetiredWithASuccessorThatNoMappedExternalCovers()
    {
        CategoryFailures<SuccessorPetExternalType, SuccessorUncoveredInternalType>().Should().BeEmpty();
    }

    [Fact]
    public void InternalDepthTwo_ShouldFail_WhenAnInternalMemberSitsThreeLevelsDeep()
    {
        ShouldFailAlone(CategoryFailures<PetExternalType, DeepInternalType>(), "Canines", "Pets", "Store", "[Parent]");
    }

    [Fact]
    public void InternalDepthTwo_ShouldLeaveASelfParentAndAParentLoopToTheParentRule()
    {
        ContentSourceCategoryChecks.InternalDepthTwo<SelfParentInternalType>().Should().BeEmpty();
        ContentSourceCategoryChecks.InternalDepthTwo<LoopInternalType>().Should().BeEmpty();
        EnumTreeChecks.ParentsValid<SelfParentInternalType>().Should().ContainSingle();
        EnumTreeChecks.ParentsValid<LoopInternalType>().Should().ContainSingle();
    }

    [Fact]
    public void ExternalAttributesPlaced_ShouldFail_WhenAnExternalMemberCarriesAParent()
    {
        ContentSourceCategoryChecks.ExternalAttributesPlaced<ParentedExternalType>().Should().ContainSingle()
            .Which.Should().Match("*ParentedExternalType.Estate*external*remove [Parent]*");
    }

    [Fact]
    public void ExternalAttributesPlaced_ShouldFail_WhenAnExternalMemberCarriesMapsFrom()
    {
        ContentSourceCategoryChecks.ExternalAttributesPlaced<MappingExternalType>().Should().ContainSingle()
            .Which.Should().Match("*MappingExternalType.Estate*external*remove [MapsFrom]*");
    }

    [Fact]
    public void InternalAttributesPlaced_ShouldFail_WhenAnInternalMemberCarriesARoute()
    {
        ContentSourceCategoryChecks.InternalAttributesPlaced<RoutedInternalType>().Should().ContainSingle()
            .Which.Should().Match("*RoutedInternalType.Estate*internal*remove [EnumRoute]*");
    }

    [Fact]
    public void InternalAttributesPlaced_ShouldFail_WhenAnInternalMemberCarriesRetired()
    {
        ContentSourceCategoryChecks.InternalAttributesPlaced<RetiredInternalType>().Should().ContainSingle()
            .Which.Should().Match("*RetiredInternalType.Estate*internal*remove [Retired]*");
    }

    [Fact]
    public void InternalAttributesPlaced_ShouldFail_WhenAnInternalMemberCarriesRetiredBy()
    {
        ContentSourceCategoryChecks.InternalAttributesPlaced<RetiredByInternalType>().Should().ContainSingle()
            .Which.Should().Match("*RetiredByInternalType.Estate*internal*remove [RetiredBy]*");
    }

    [Fact]
    public void MemberValuesDistinct_ShouldFail_WhenTwoExternalMembersShareAValue()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.MemberValuesDistinct<SharedValueExternalType>(), "SharedValueExternalType", "First", "Second", "value");
    }

    [Fact]
    public void MemberValuesDistinct_ShouldFail_WhenTwoInternalMembersShareAValue()
    {
        ShouldFailOnce(ContentSourceCategoryChecks.MemberValuesDistinct<SharedValueInternalType>(), "SharedValueInternalType", "First", "Second", "value");
    }

    [Fact]
    public void Mappings_ShouldNotNestOneMappedExternalUnderAnother_ShouldFailNamingTheRule_OnABrokenRegistration()
    {
        var check = new NestedConformance().Mappings_ShouldNotNestOneMappedExternalUnderAnother;

        check.Should().Throw<XunitException>().WithMessage("MappingExternalNotNested fails 1 time(s):*Puppies*Dogs*");
    }

    [Fact]
    public void InternalMembers_ShouldCarryNoExternalAttributes_ShouldFailNamingTheRule_OnABrokenRegistration()
    {
        var check = new RoutedInternalConformance().InternalMembers_ShouldCarryNoExternalAttributes;

        check.Should().Throw<XunitException>().WithMessage("InternalAttributePlaced fails 1 time(s):*RoutedInternalType.Estate*");
    }

    private static IReadOnlyList<string> CategoryFailures<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        return
        [
            .. ContentSourceCategoryChecks.ExternalRoutesDeclared<TExternal>(),
            .. ContentSourceCategoryChecks.ExternalRoutePatternIsEcas<TExternal>(),
            .. ContentSourceCategoryChecks.MappingOnLeavesOnly<TExternal, TInternal>(),
            .. ContentSourceCategoryChecks.MappedExternalsNotNested<TExternal, TInternal>(),
            .. ContentSourceCategoryChecks.ExternalLeavesCovered<TExternal, TInternal>(),
            .. ContentSourceCategoryChecks.InternalDepthTwo<TInternal>(),
            .. ContentSourceCategoryChecks.ExternalAttributesPlaced<TExternal>(),
            .. ContentSourceCategoryChecks.InternalAttributesPlaced<TInternal>(),
            .. ContentSourceCategoryChecks.MemberValuesDistinct<TExternal>(),
            .. ContentSourceCategoryChecks.MemberValuesDistinct<TInternal>(),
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

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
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

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    public enum UnroutedExternalType
    {
        [EnumDisplayName("Animals")]
        Animals = 1,

        [EnumDisplayName("Dogs")]
        [EnumRoute("/animals/dogs/")]
        Dogs,
    }

    public enum BareInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,
    }

    // Declares no [EnumRoutePattern]: ExternalRoutePatternDeclared's to report, once.
    public enum UnpatternedExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/animals/")]
        Animals = 1,
    }

    public enum UnpatternedInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(UnpatternedExternalType.Animals)]
        Pets,
    }

    // Declares a pattern that loosens ECA's: its routes match it, ECA's format does not.
    [EnumRoutePattern("^/.*$")]
    public enum LoosePatternExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/Animals/")]
        Animals = 1,
    }

    public enum LoosePatternInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(LoosePatternExternalType.Animals)]
        Pets,
    }

    // Declares a pattern that narrows ECA's: its second route breaks it, though ECA's format admits it.
    [EnumRoutePattern("^/[a-z]+/$")]
    public enum StrictPatternExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/animals/")]
        Animals = 1,

        [EnumDisplayName("Pet food")]
        [EnumRoute("/pet-food/")]
        PetFood,
    }

    public enum StrictPatternInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(StrictPatternExternalType.Animals, StrictPatternExternalType.PetFood)]
        Pets,
    }

    public enum SelfParentInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Goods)]
        [MapsFrom(PetExternalType.Food)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum LoopInternalType
    {
        [EnumDisplayName("Store")]
        [Parent(Goods)]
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

    public enum ParentMapsInternalType
    {
        [EnumDisplayName("Store")]
        [MapsFrom(PetExternalType.Gifts)]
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
        [MapsFrom(PetExternalType.Toys)]
        Playthings,
    }

    public enum UnmappedLeafInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        Playthings,
    }

    public enum EmptyListInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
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

    public enum DeepInternalType
    {
        [EnumDisplayName("Store")]
        Store = 1,

        [EnumDisplayName("Pets")]
        [Parent(Store)]
        Pets,

        [EnumDisplayName("Canines")]
        [Parent(Pets)]
        [MapsFrom(PetExternalType.Dogs, PetExternalType.Cats)]
        Canines,

        [EnumDisplayName("Goods")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Food)]
        Goods,

        [EnumDisplayName("Playthings")]
        [Parent(Store)]
        [MapsFrom(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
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

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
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

    public enum ParentedExternalType
    {
        [EnumDisplayName("Estate")]
        [EnumRoute("/nedvizhimost/")]
        [Parent(PetInternalType.Store)]
        Estate = 1,
    }

    public enum MappingExternalType
    {
        [EnumDisplayName("Estate")]
        [EnumRoute("/nedvizhimost/")]
        [MapsFrom(Estate)]
        Estate = 1,
    }

    public enum RoutedInternalType
    {
        [EnumDisplayName("Estate")]
        [EnumRoute("/nedvizhimost/")]
        Estate = 1,
    }

    public enum RetiredInternalType
    {
        [EnumDisplayName("Estate")]
        [Retired]
        Estate = 1,
    }

    public enum RetiredByInternalType
    {
        [EnumDisplayName("Estate")]
        [RetiredBy(PetExternalType.Animals)]
        Estate = 1,
    }

    public enum SharedValueExternalType
    {
        [EnumDisplayName("First")]
        [EnumRoute("/first/")]
        First = 1,

        [EnumDisplayName("Second")]
        [EnumRoute("/second/")]
        Second = 1,
    }

    public enum SharedValueInternalType
    {
        [EnumDisplayName("First")]
        First = 1,

        [EnumDisplayName("Second")]
        Second = 1,
    }

    // Not public, so xUnit does not run their inherited facts; the tests above call one fact each.
    private sealed class NestedConformance : ContentSourceCategoryConformance<PetExternalType, NestedInternalType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
    }

    private sealed class RoutedInternalConformance : ContentSourceCategoryConformance<PetExternalType, RoutedInternalType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
    }
}
