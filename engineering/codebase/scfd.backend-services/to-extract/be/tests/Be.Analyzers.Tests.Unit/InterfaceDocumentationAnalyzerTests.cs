using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Analyzers;

namespace Be.Analyzers.Tests.Unit;

/// <summary>WODDOC001 reports an undocumented implementation, only where its build property switches it on.</summary>
public sealed class InterfaceDocumentationAnalyzerTests
{
    private const string Reader = """
        public interface IReader { void Read(); void Close(); }
        public sealed class Reader : IReader
        {
            public void Read() { }
            /// <inheritdoc />
            public void Close() { }
        }
        """;

    [Fact]
    public async Task Analyze_ShouldReportAnImplementation_WhenItInheritsNoDocs()
    {
        var found = await AnalyzerRun.OfAsync(new InterfaceDocumentationAnalyzer(), Reader, ("build_property.RequireInheritdoc", "true"));

        found.Select(report => (report.Id, report.GetMessage())).Should()
            .Equal(("WODDOC001", "Document interface implementation 'Read' with a root-level <inheritdoc />"));
    }

    [Theory]
    [InlineData("false")]
    [InlineData("")]
    public async Task Analyze_ShouldReportNothing_WhenTheBuildPropertyIsNotTrue(string gate)
    {
        var found = await AnalyzerRun.OfAsync(new InterfaceDocumentationAnalyzer(), Reader, ("build_property.RequireInheritdoc", gate));

        found.Should().BeEmpty();
    }
}
