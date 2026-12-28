using System.Text;
using AwesomeAssertions;
using Eca.Testing.Tests.Unit.ContentPackages;
using WoD.Sdk.Beta.Be.Eca.Logos;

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

    [Theory]
    [InlineData("<a href=\"javascript:alert(1)\"><path d=\"M0 0\"/></a>")]
    [InlineData("<a xmlns:x=\"http://www.w3.org/1999/xlink\" x:href=\"javascript:alert(1)\"/>")]
    [InlineData("<set attributeName=\"onload\" to=\"alert(1)\"/>")]
    [InlineData("<animate attributeName=\"href\" values=\"javascript:alert(1)\"/>")]
    [InlineData("<foreignObject><body xmlns=\"http://www.w3.org/1999/xhtml\"/></foreignObject>")]
    [InlineData("<path xmlns=\"http://www.w3.org/1999/xhtml\"/>")]
    [InlineData("<g href=\"https://example.com/\"/>")]
    [InlineData("<rect fill=\"url(https://example.com/paint.svg#a)\"/>")]
    [InlineData("<rect fill=\"\\75rl(https://example.com/paint.svg#a)\"/>")]
    public void FailureOf_ShouldFail_AnythingOutsideTheFixedElementsAndAttributes(string inner)
    {
        var content = $"<svg xmlns=\"http://www.w3.org/2000/svg\">{inner}</svg>";

        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().StartWith("Supply the logo without a script");
    }

    [Fact]
    public void FailureOf_ShouldFail_AProcessingInstruction()
    {
        var content = "<?xml-stylesheet href=\"https://example.com/a.css\"?><svg xmlns=\"http://www.w3.org/2000/svg\"/>";

        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().StartWith("Supply the logo without a script");
    }

    [Fact]
    public void FailureOf_ShouldPass_TheShapesTheDeclaredAndTestLogosDraw()
    {
        var content = "<?xml version=\"1.0\"?><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 8 8\" width=\"8\" height=\"8\" id=\"a\">"
            + "<title>a</title><!-- mark --><g transform=\"scale(1)\" fill=\"none\" stroke=\"#000\" stroke-width=\"1\" stroke-linecap=\"round\" "
            + "stroke-linejoin=\"round\"><rect width=\"8\" height=\"8\" rx=\"1\"/><circle cx=\"4\" cy=\"4\" r=\"4\"/><path d=\"M0 0\"/></g></svg>";

        LogoChecks.FailureOf(SampleDeclarations.Logo(content)).Should().BeNull();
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
