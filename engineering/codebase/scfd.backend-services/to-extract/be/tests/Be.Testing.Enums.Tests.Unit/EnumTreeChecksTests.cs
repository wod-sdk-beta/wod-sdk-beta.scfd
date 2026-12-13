using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumTreeChecks"/> on a passing and a broken tree.</summary>
public sealed class EnumTreeChecksTests
{
    private const string RoutePattern = "^/([a-z0-9_-]+/)+\\z";

    [Fact]
    public void ParentsValid_ShouldPass_ASoundTree()
    {
        EnumTreeChecks.ParentsValid<SampleSectionType>().Should().BeEmpty();
        EnumTreeChecks.ParentLoopsOf<SampleSectionType>().Should().BeEmpty();
    }

    [Fact]
    public void ParentsValid_ShouldFail_WhenAMemberIsItsOwnParent()
    {
        EnumTreeChecks.ParentsValid<SelfParentType>().Should().ContainSingle()
            .Which.Should().ContainAll("Goods", "its own", "[Parent]");
    }

    [Fact]
    public void ParentsValid_ShouldFail_WhenAParentChainLoops()
    {
        EnumTreeChecks.ParentsValid<LoopType>().Should().ContainSingle()
            .Which.Should().ContainAll("loop", "Store", "Goods");
        EnumTreeChecks.ParentLoopsOf<LoopType>().Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new[] { LoopType.Store, LoopType.Goods });
    }

    [Fact]
    public void ParentsValid_ShouldFail_WhenAParentIsNoDefinedMember()
    {
        EnumTreeChecks.ParentsValid<UndefinedParentType>().Should().ContainSingle()
            .Which.Should().Match("*UndefinedParentType.Child*[Parent]*42*");
    }

    [Fact]
    public void ParentsValid_ShouldFail_WhenAParentIsAMemberOfAnotherEnum()
    {
        EnumTreeChecks.ParentsValid<ForeignParentType>().Should().ContainSingle()
            .Which.Should().Match("*ForeignParentType.Child*[Parent]*SelfParentType*");
    }

    [Fact]
    public void Parents_ShouldBeValid_ShouldFailNamingTheRule_WhenAMemberIsItsOwnParent()
    {
        var check = new SelfParentConformance().Parents_ShouldBeValid;

        check.Should().Throw<XunitException>().WithMessage("ParentValid fails 1 time(s):*Goods*");
    }

    [Fact]
    public void DepthAtMost_ShouldFail_WhenAnInternalMemberSitsThreeLevelsDeep()
    {
        ShouldFailOnce(EnumTreeChecks.DepthAtMost<DeepInternalType>(2, "internal"), "Canines", "Pets", "Store", "[Parent]");
    }

    [Fact]
    public void DepthAtMost_ShouldLeaveASelfParentAndAParentLoopToTheParentRule()
    {
        EnumTreeChecks.DepthAtMost<SelfParentInternalType>(2, "internal").Should().BeEmpty();
        EnumTreeChecks.DepthAtMost<LoopInternalType>(2, "internal").Should().BeEmpty();
        EnumTreeChecks.ParentsValid<SelfParentInternalType>().Should().ContainSingle();
        EnumTreeChecks.ParentsValid<LoopInternalType>().Should().ContainSingle();
    }

    private static void ShouldFailOnce(IReadOnlyList<string> failures, params string[] named)
    {
        failures.Should().ContainSingle().Which.Should().ContainAll(named);
    }

    public enum SelfParentType
    {
        Store = 1,

        [Parent(Store)]
        Pets,

        [Parent(Goods)]
        Goods,
    }

    public enum LoopType
    {
        [Parent(Goods)]
        Store = 1,

        [Parent(Store)]
        Pets,

        [Parent(Store)]
        Goods,
    }

    public enum UndefinedParentType
    {
        Top = 1,

        [Parent((UndefinedParentType)42)]
        Child,
    }

    public enum ForeignParentType
    {
        Top = 1,

        [Parent(SelfParentType.Store)]
        Child,
    }

    // Not public, so xUnit does not run its inherited fact; the test above calls it.
    private sealed class SelfParentConformance : EnumTreeConformance<SelfParentType>;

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
}
