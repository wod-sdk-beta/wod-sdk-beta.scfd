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
}
