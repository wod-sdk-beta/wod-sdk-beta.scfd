using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumMapChecks"/> on a passing and a broken map.</summary>
public sealed class EnumMapChecksTests
{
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
}
