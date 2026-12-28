using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODDOC002 reports a doc tag over one line of 120 characters.</summary>
public sealed class DocumentationBudgetAnalyzerTests
{
    [Fact]
    public async Task Analyze_ShouldReportATag_WhenItRunsOver120CharactersOrSpansLines()
    {
        var found = await AnalyzerRun.OfAsync(new DocumentationBudgetAnalyzer(),
            "/// <summary>" + new string('x', 120) + "</summary>\npublic class Long;\n"
            + "/// <summary>\n/// Spread.\n/// </summary>\npublic class Spread;\n"
            + "/// <summary>Within both.</summary>\npublic class Kept;\n");

        found.Select(report => report.Id).Should().AllBe("WODDOC002");
        found.Select(report => report.Location.GetLineSpan().StartLinePosition.Line).Order().Should().Equal(0, 2);
    }

    [Theory]
    [InlineData("/// <summary>Reads the <see cref=\"object\" />\n/// and closes it.</summary>\npublic class Spread;")]
    [InlineData("/// <param\n/// name=\"x\">Spread.</param>\npublic class Spread;")]
    public async Task Analyze_ShouldReportATagThatSpreads_WhateverItsFirstLineEndsIn(string code)
    {
        var found = await AnalyzerRun.OfAsync(new DocumentationBudgetAnalyzer(), code);

        found.Should().ContainSingle().Which.GetMessage().Should().Contain("spans lines");
    }

    [Fact]
    public async Task Analyze_ShouldReportNothing_WhenATagClosesItselfOrFourSlashesStartALine()
    {
        var found = await AnalyzerRun.OfAsync(new DocumentationBudgetAnalyzer(),
            "/// <param name=\"x\" />\npublic class Kept;\n" + new string('/', 160) + "\npublic class Divided;\n");

        found.Should().BeEmpty();
    }
}
