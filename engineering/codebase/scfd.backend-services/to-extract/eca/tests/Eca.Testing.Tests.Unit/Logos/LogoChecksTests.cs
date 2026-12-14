using System.Text;
using AwesomeAssertions;
using Eca.Testing.Tests.Unit.ContentPackages;
using WoD.Sdk.Beta.Be.Eca.Testing.Logos;

namespace Eca.Testing.Tests.Unit.Logos;

public sealed class LogoChecksTests
{
    [Fact]
    public void FailureOf_ShouldPass_AnSvg()
    {
        LogoChecks.FailureOf(SampleDeclarations.Logo()).Should().BeNull();
    }

    [Fact]
    public void FailureOf_ShouldSkip_ANullLogoAndAnEmptyOne()
    {
        LogoChecks.FailureOf(null).Should().BeNull();
        LogoChecks.FailureOf(SampleDeclarations.Logo("")).Should().BeNull();
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\">")]
    [InlineData("plain text")]
    public void FailureOf_ShouldFail_ADocumentThatIsNotWellFormed(string content)
    {
        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().StartWith("Supply the logo as a well-formed SVG document");
    }

    [Theory]
    [InlineData("<svg viewBox=\"0 0 1 1\"/>")]
    [InlineData("<html xmlns=\"http://www.w3.org/2000/svg\"/>")]
    public void FailureOf_ShouldFail_ARootThatIsNotSvgInTheSvgNamespace(string content)
    {
        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().StartWith("Supply the logo with an svg root element");
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>")]
    public void FailureOf_ShouldFail_AScriptOrAnEventHandler(string content)
    {
        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().StartWith("Supply the logo without a script");
    }

    [Fact]
    public void FailureOf_ShouldRefuse_ADocumentTypeDeclaration()
    {
        var content = "<!DOCTYPE svg [<!ENTITY x \"y\">]><svg xmlns=\"http://www.w3.org/2000/svg\">&x;</svg>";

        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().StartWith("Supply the logo as a well-formed SVG document");
    }

    [Fact]
    public void FailureOf_ShouldReadAnSvgThatHoldsAByteOrderMark()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(SampleDeclarations.Svg)).ToArray();

        LogoChecks.FailureOf(SampleDeclarations.Logo() with { Content = bytes }).Should().BeNull();
    }
}
