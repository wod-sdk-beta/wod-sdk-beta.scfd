using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins <see cref="EnumDisplayNameChecks"/> on a passing and a broken declaration.</summary>
public sealed class EnumDisplayNameChecksTests
{
    [Fact]
    public void Declared_ShouldPass_AnEnumWhoseMembersAllDeclareAName()
    {
        EnumDisplayNameChecks.Declared<SampleAisleType>().Should().BeEmpty();
        EnumDisplayNameChecks.Declared<SampleSectionType>().Should().BeEmpty();
    }

    [Fact]
    public void Declared_ShouldFail_WhenAMemberDeclaresNoDisplayName()
    {
        EnumDisplayNameChecks.Declared<UnnamedType>().Should().ContainSingle()
            .Which.Should().ContainAll("UnnamedType.Dogs", "[EnumDisplayName(");
    }

    [Fact]
    public void Declared_ShouldFail_WhenADisplayNameIsBlank()
    {
        EnumDisplayNameChecks.Declared<BlankNameType>().Should().ContainSingle()
            .Which.Should().ContainAll("BlankNameType.Dogs", "[EnumDisplayName(");
    }

    [Fact]
    public void DisplayNames_ShouldBeDeclared_ShouldFailNamingTheRule_WhenAMemberDeclaresNone()
    {
        var check = new UnnamedConformance().DisplayNames_ShouldBeDeclared;

        check.Should().Throw<XunitException>().WithMessage("DisplayNameDeclared fails 1 time(s):*Dogs*");
    }

    public enum UnnamedType
    {
        [EnumDisplayName("Animals")]
        Animals = 1,

        Dogs,
    }

    public enum BlankNameType
    {
        [EnumDisplayName("Animals")]
        Animals = 1,

        [EnumDisplayName("  ")]
        Dogs,
    }

    // Not public, so xUnit does not run its inherited fact; the test above calls it.
    private sealed class UnnamedConformance : EnumDisplayNameConformance<UnnamedType>;
}
