using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumMemberChecks"/> on a passing and a broken declaration.</summary>
public sealed class EnumMemberChecksTests
{
    private const string RoutePattern = "^/([a-z0-9_-]+/)+\\z";

    [Fact]
    public void AttributesAbsent_ShouldFail_WhenAnExternalMemberCarriesAParent()
    {
        EnumMemberChecks.AttributesAbsent<ParentedExternalType>("external", TargetAttributes).Should().ContainSingle()
            .Which.Should().Match("*ParentedExternalType.Estate*external*remove [Parent]*");
    }

    [Fact]
    public void AttributesAbsent_ShouldFail_WhenAnExternalMemberCarriesMapsFrom()
    {
        EnumMemberChecks.AttributesAbsent<MappingExternalType>("external", TargetAttributes).Should().ContainSingle()
            .Which.Should().Match("*MappingExternalType.Estate*external*remove [MapsFrom]*");
    }

    [Fact]
    public void AttributesAbsent_ShouldFail_WhenAnInternalMemberCarriesARoute()
    {
        EnumMemberChecks.AttributesAbsent<RoutedInternalType>("internal", SourceAttributes).Should().ContainSingle()
            .Which.Should().Match("*RoutedInternalType.Estate*internal*remove [EnumRoute]*");
    }

    [Fact]
    public void AttributesAbsent_ShouldFail_WhenAnInternalMemberCarriesRetired()
    {
        EnumMemberChecks.AttributesAbsent<RetiredInternalType>("internal", SourceAttributes).Should().ContainSingle()
            .Which.Should().Match("*RetiredInternalType.Estate*internal*remove [Retired]*");
    }

    [Fact]
    public void AttributesAbsent_ShouldFail_WhenAnInternalMemberCarriesRetiredBy()
    {
        EnumMemberChecks.AttributesAbsent<RetiredByInternalType>("internal", SourceAttributes).Should().ContainSingle()
            .Which.Should().Match("*RetiredByInternalType.Estate*internal*remove [RetiredBy]*");
    }

    [Fact]
    public void ValuesDistinct_ShouldFail_WhenTwoExternalMembersShareAValue()
    {
        ShouldFailOnce(EnumMemberChecks.ValuesDistinct<SharedValueExternalType>(), "SharedValueExternalType", "First", "Second", "value");
    }

    [Fact]
    public void ValuesDistinct_ShouldFail_WhenTwoInternalMembersShareAValue()
    {
        ShouldFailOnce(EnumMemberChecks.ValuesDistinct<SharedValueInternalType>(), "SharedValueInternalType", "First", "Second", "value");
    }

    /// <summary>G4: two members whose names read alike in snake_case would share one stored key.</summary>
    [Fact]
    public void SnakeCaseNamesDistinct_ShouldFail_TwoMembersThatShareASnakeCaseName()
    {
        ShouldFailOnce(EnumMemberChecks.SnakeCaseNamesDistinct<CollidingType>(), "TVStand", "TvStand", "tv_stand");
        EnumMemberChecks.SnakeCaseNamesDistinct<PetExternalType>().Should().BeEmpty();
    }

    private static void ShouldFailOnce(IReadOnlyList<string> failures, params string[] named)
    {
        failures.Should().ContainSingle().Which.Should().ContainAll(named);
    }
    private static readonly Type[] SourceAttributes = [typeof(EnumRouteAttribute), typeof(RetiredAttribute), typeof(RetiredByAttribute)];
    private static readonly Type[] TargetAttributes = [typeof(ParentAttribute), typeof(MapsFromAttribute)];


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

    /// <summary>Two members whose names share one snake_case name.</summary>
    public enum CollidingType
    {
        /// <summary>Reads tv_stand.</summary>
        TVStand = 1,

        /// <summary>Reads tv_stand too.</summary>
        TvStand,
    }
}
