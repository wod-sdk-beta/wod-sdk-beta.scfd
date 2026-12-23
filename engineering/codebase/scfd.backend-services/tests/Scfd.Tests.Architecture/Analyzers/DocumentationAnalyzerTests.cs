using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Scfd.InterfaceDocumentation;

namespace Scfd.Tests.Architecture.Analyzers;

/// <summary>Each of the build's own analyzers reports the case it exists for.</summary>
public sealed class DocumentationAnalyzerTests
{
    [Fact]
    public async Task InterfaceDocumentation_ShouldReportAnImplementation_WhenItInheritsNoDocs()
    {
        var found = await AnalyzeAsync(new InterfaceDocumentationAnalyzer(), """
            public interface IReader { void Read(); void Close(); }
            public sealed class Reader : IReader
            {
                public void Read() { }
                /// <inheritdoc />
                public void Close() { }
            }
            """);

        var report = Assert.Single(found);
        Assert.Equal(("WODDOC001", "Document interface implementation 'Read' with a root-level <inheritdoc />"),
            (report.Id, report.GetMessage()));
    }

    [Fact]
    public async Task DocumentationBudget_ShouldReportATag_WhenItRunsOver120CharactersOrSpansLines()
    {
        var found = await AnalyzeAsync(new DocumentationBudgetAnalyzer(),
            "/// <summary>" + new string('x', 120) + "</summary>\npublic class Long;\n"
            + "/// <summary>\n/// Spread.\n/// </summary>\npublic class Spread;\n"
            + "/// <summary>Within both.</summary>\npublic class Kept;\n");

        Assert.All(found, report => Assert.Equal("WODDOC002", report.Id));
        Assert.Equal([0, 2], found.Select(report => report.Location.GetLineSpan().StartLinePosition.Line).Order());
    }

    // The rules are off until switched on, as .editorconfig does for a project; the gate is WODDOC001's build property.
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(DiagnosticAnalyzer analyzer, string code)
    {
        var parse = new CSharpParseOptions(documentationMode: DocumentationMode.Diagnose);
        var compilation = CSharpCompilation.Create("Sample", [CSharpSyntaxTree.ParseText(code, parse)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                specificDiagnosticOptions: analyzer.SupportedDiagnostics.Select(rule => KeyValuePair.Create(rule.Id, ReportDiagnostic.Warn))));

        return compilation.WithAnalyzers([analyzer], new AnalyzerOptions([], new GateOptionsProvider())).GetAnalyzerDiagnosticsAsync();
    }

    /// <summary>The options of a project whose implementations must inherit their docs.</summary>
    private sealed class GateOptionsProvider : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new GateOptions();

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class GateOptions : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value)
        {
            value = "true";

            return key == "build_property.RequireInheritdoc";
        }
    }
}
