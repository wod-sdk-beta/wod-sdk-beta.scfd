using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumRouteChecks"/> on a passing and a broken declaration.</summary>
public sealed class EnumRouteChecksTests
{
    private const string RoutePatternName = "SampleRouteConstants.RoutePattern";

    private const string RoutePattern = "^/([a-z0-9_-]+/)+$";

    [Fact]
    public void TheRouteChecks_ShouldPass_TheSampleAisles()
    {
        EnumRouteChecks.PatternDeclared<SampleAisleType>().Should().BeEmpty();
        EnumRouteChecks.RoutesMatchPattern<SampleAisleType>().Should().BeEmpty();
        EnumRouteChecks.RoutesUnique<SampleAisleType>().Should().BeEmpty();
    }

    [Fact]
    public void PatternDeclared_ShouldFail_WhenTheEnumDeclaresNoRoutePattern()
    {
        EnumRouteChecks.PatternDeclared<UnpatternedType>().Should().ContainSingle()
            .Which.Should().ContainAll("UnpatternedType", "[EnumRoutePattern(", "declares no route pattern");
    }

    [Fact]
    public void PatternDeclared_ShouldFail_WhenThePatternIsNoRegularExpression()
    {
        EnumRouteChecks.PatternDeclared<BrokenPatternType>().Should().ContainSingle()
            .Which.Should().ContainAll("BrokenPatternType", "regular expression", "'^/[a-z+/$'");
    }

    [Fact]
    public void RoutesMatchPattern_ShouldLeaveAMissingOrBrokenPatternToPatternDeclared()
    {
        EnumRouteChecks.RoutesMatchPattern<UnpatternedType>().Should().BeEmpty();
        EnumRouteChecks.RoutesMatchPattern<BrokenPatternType>().Should().BeEmpty();
    }

    [Fact]
    public void RoutesMatchPattern_ShouldFail_ForEachRouteNotInThePattern()
    {
        var failures = EnumRouteChecks.RoutesMatchPattern<MalformedRouteType>();

        failures.Should().HaveCount(4);
        failures.Should().Contain(message => message.Contains("Food") && message.Contains("'https://www.shop.example/food/'"))
            .And.Contain(message => message.Contains("Toys") && message.Contains("'/toys'"))
            .And.Contain(message => message.Contains("Treats") && message.Contains("'/Treats/'"))
            .And.Contain(message => message.Contains("Beds") && message.Contains("'/beds/?page=2'"));
    }

    [Fact]
    public void RoutesMatchPattern_ShouldHoldTheRoutesToTheEnumsOwnPattern()
    {
        EnumRouteChecks.RoutesMatchPattern<StrictPatternType>().Should().ContainSingle()
            .Which.Should().ContainAll("PetFood", "'/pet-food/'", "^/[a-z]+/$");
    }

    [Fact]
    public void RoutesUnique_ShouldFail_WhenTwoRoutesAreTheSame()
    {
        EnumRouteChecks.RoutesUnique<SharedRouteType>().Should().ContainSingle()
            .Which.Should().ContainAll("Food, Toys", "/food/");
    }

    [Fact]
    public void Routes_ShouldBeUnique_ShouldFailNamingTheRule_WhenTwoRoutesAreTheSame()
    {
        var check = new SharedRouteConformance().Routes_ShouldBeUnique;

        check.Should().Throw<XunitException>().WithMessage("RouteUnique fails 1 time(s):*Food, Toys*");
    }

    [Fact]
    public void RoutePattern_ShouldBeDeclared_ShouldFailNamingTheRule_WhenTheEnumDeclaresNone()
    {
        var check = new UnpatternedConformance().RoutePattern_ShouldBeDeclared;

        check.Should().Throw<XunitException>().WithMessage("RoutePatternDeclared fails 1 time(s):*UnpatternedType*");
    }

    [Fact]
    public void RoutesDeclared_ShouldFail_WhenAnExternalMemberCarriesNoRoute()
    {
        ShouldFailOnce(EnumRouteChecks.RoutesDeclared<UnroutedExternalType>("external category"), "Animals", "[EnumRoute(");
    }

    [Fact]
    public void PatternIs_ShouldFail_WhenTheExternalEnumDeclaresNoRoutePattern()
    {
        var failures = EnumRouteChecks.PatternIs<UnpatternedExternalType>(RoutePattern, RoutePatternName, "external category");

        ShouldFailOnce(failures, "UnpatternedExternalType", "[EnumRoutePattern(", "declares no route pattern");
    }

    [Fact]
    public void PatternIs_ShouldFail_WhenTheDeclaredPatternLoosensTheExpectedFormat()
    {
        var failures = EnumRouteChecks.PatternIs<LoosePatternExternalType>(RoutePattern, RoutePatternName, "external category");

        ShouldFailOnce(failures, "LoosePatternExternalType", "'^/.*$'", "RoutePattern");
    }

    [Fact]
    public void PatternIs_ShouldFail_WhenTheDeclaredPatternNarrowsTheExpectedFormat_WhileTheRoutesAreHeldToTheEnumsOwn()
    {
        ShouldFailOnce(EnumRouteChecks.PatternIs<StrictPatternExternalType>(RoutePattern, RoutePatternName, "external category"), "StrictPatternExternalType", "'^/[a-z]+/$'");
        ShouldFailOnce(EnumRouteChecks.RoutesMatchPattern<StrictPatternExternalType>(), "PetFood", "'/pet-food/'", "^/[a-z]+/$");
    }

    [Fact]
    public void PatternIs_ShouldPass_TheEnumWhosePatternIsTheExpectedFormat()
    {
        EnumRouteChecks.PatternIs<PetExternalType>(RoutePattern, RoutePatternName, "external category").Should().BeEmpty();
    }

    private static void ShouldFailOnce(IReadOnlyList<string> failures, params string[] named)
    {
        failures.Should().ContainSingle().Which.Should().ContainAll(named);
    }

    public enum UnpatternedType
    {
        [EnumRoute("/animals/")]
        Animals = 1,
    }

    [EnumRoutePattern("^/[a-z+/$")]
    public enum BrokenPatternType
    {
        [EnumRoute("/animals/")]
        Animals = 1,
    }

    [EnumRoutePattern(RoutePattern)]
    public enum MalformedRouteType
    {
        [EnumRoute("https://www.shop.example/food/")]
        Food = 1,

        [EnumRoute("/toys")]
        Toys,

        [EnumRoute("/Treats/")]
        Treats,

        [EnumRoute("/beds/?page=2")]
        Beds,

        [EnumRoute("/gifts/")]
        Gifts,
    }

    // Declares a pattern that narrows the common one: its second route breaks it, though the common format admits it.
    [EnumRoutePattern("^/[a-z]+/$")]
    public enum StrictPatternType
    {
        [EnumRoute("/animals/")]
        Animals = 1,

        [EnumRoute("/pet-food/")]
        PetFood,
    }

    [EnumRoutePattern(RoutePattern)]
    public enum SharedRouteType
    {
        [EnumRoute("/food/")]
        Food = 1,

        [EnumRoute("/food/")]
        Toys,

        [EnumRoute("/gifts/")]
        Gifts,
    }

    // Not public, so xUnit does not run their inherited facts; the tests above call one fact each.
    private sealed class SharedRouteConformance : EnumRouteConformance<SharedRouteType>;

    private sealed class UnpatternedConformance : EnumRouteConformance<UnpatternedType>;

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

    [EnumRoutePattern(RoutePattern)]
    public enum UnroutedExternalType
    {
        [EnumDisplayName("Animals")]
        Animals = 1,

        [EnumDisplayName("Dogs")]
        [EnumRoute("/animals/dogs/")]
        Dogs,
    }

    // Declares no [EnumRoutePattern]: SourceRoutePatternDeclared's to report, once.
    public enum UnpatternedExternalType
    {
        [EnumDisplayName("Animals")]
        [EnumRoute("/animals/")]
        Animals = 1,
    }

    // Declares a pattern that loosens the expected one: its routes match it, the expected pattern does not.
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

    // Declares a pattern that narrows the expected one: its second route breaks it, though the expected pattern admits it.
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
}
