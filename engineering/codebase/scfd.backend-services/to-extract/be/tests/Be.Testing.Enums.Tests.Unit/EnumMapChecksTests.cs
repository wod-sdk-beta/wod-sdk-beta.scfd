using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumMapChecks"/> on a passing and a broken map.</summary>
public sealed class EnumMapChecksTests
{
    private const string RoutePattern = "^/([a-z0-9_-]+/)+\\z";
    private static readonly EnumMapWording Wording = new("external", "internal", "category");

    [Fact]
    public void SourcesMappedOnce_ShouldPass_AMapThatListsEachSourceOnce()
    {
        EnumMapChecks.SourcesMappedOnce<SampleAisleType, SampleSectionType>().Should().BeEmpty();
    }

    [Fact]
    public void SourcesMappedOnce_ShouldFail_WhenTwoTargetsMapTheSameSource()
    {
        EnumMapChecks.SourcesMappedOnce<PetType, TwiceAcrossType>().Should().ContainSingle()
            .Which.Should().ContainAll("Toys", "Goods", "Playthings");
    }

    [Fact]
    public void SourcesMappedOnce_ShouldFail_WhenOneTargetMapsASourceTwice()
    {
        EnumMapChecks.SourcesMappedOnce<PetType, TwiceWithinType>().Should().ContainSingle()
            .Which.Should().ContainAll("Toys", "Playthings");
    }

    [Fact]
    public void SourcesMappedOnce_ShouldFail_WhenASourceIsNoDefinedMember()
    {
        EnumMapChecks.SourcesMappedOnce<PetType, UndefinedSourceType>().Should().ContainSingle()
            .Which.Should().Match("*UndefinedSourceType.Leaf*[MapsFrom]*99*");
    }

    [Fact]
    public void Map_ShouldListEachSourceOnce_ShouldFailNamingTheRule_WhenTwoTargetsMapTheSameSource()
    {
        var check = new TwiceAcrossConformance().Map_ShouldListEachSourceOnce;

        check.Should().Throw<XunitException>().WithMessage("SourceMappedOnce fails 1 time(s):*Toys*");
    }

    [Fact]
    public void MappedOnLeavesOnly_ShouldFail_WhenAParentCarriesMapsFrom()
    {
        ShouldFailOnce(EnumMapChecks.MappedOnLeavesOnly<PetExternalType, ParentMapsInternalType>(Wording), "Store", "children", "[MapsFrom]");
    }

    [Fact]
    public void MappedOnLeavesOnly_ShouldFail_WhenALeafCarriesNoMapsFrom()
    {
        ShouldFailOnce(EnumMapChecks.MappedOnLeavesOnly<PetExternalType, UnmappedLeafInternalType>(Wording), "Playthings", "leaf");
    }

    [Fact]
    public void MappedOnLeavesOnly_ShouldFail_WhenALeafNamesNoExternalCategory()
    {
        ShouldFailOnce(EnumMapChecks.MappedOnLeavesOnly<PetExternalType, EmptyListInternalType>(Wording), "Goods", "leaf");
    }

    private static void ShouldFailOnce(IReadOnlyList<string> failures, params string[] named)
    {
        failures.Should().ContainSingle().Which.Should().ContainAll(named);
    }

    public enum PetType
    {
        Dogs = 1,
        Cats,
        Food,
        Toys,
        Gifts,
    }

    public enum TwiceAcrossType
    {
        [MapsFrom(PetType.Dogs, PetType.Cats)]
        Pets = 1,

        [MapsFrom(PetType.Food, PetType.Toys)]
        Goods,

        [MapsFrom(PetType.Toys, PetType.Gifts)]
        Playthings,
    }

    public enum TwiceWithinType
    {
        [MapsFrom(PetType.Dogs, PetType.Cats)]
        Pets = 1,

        [MapsFrom(PetType.Food)]
        Goods,

        [MapsFrom(PetType.Toys, PetType.Toys, PetType.Gifts)]
        Playthings,
    }

    public enum UndefinedSourceType
    {
        [MapsFrom((PetType)99)]
        Leaf = 1,
    }

    // Not public, so xUnit does not run its inherited fact; the test above calls it.
    private sealed class TwiceAcrossConformance : EnumMapConformance<PetType, TwiceAcrossType>;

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
}
