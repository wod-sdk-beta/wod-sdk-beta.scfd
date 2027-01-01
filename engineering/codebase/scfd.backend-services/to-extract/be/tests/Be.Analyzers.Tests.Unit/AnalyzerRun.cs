using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Be.Analyzers.Tests.Unit;

/// <summary>Runs one analyzer over a snippet, its rules switched on, with the given options and extra files.</summary>
internal static class AnalyzerRun
{
    internal static Task<ImmutableArray<Diagnostic>> OfAsync(
        DiagnosticAnalyzer analyzer,
        string code,
        params (string Key, string Value)[] options)
    {
        return WithFilesAsync(analyzer, code, [], options);
    }

    /// <summary>Runs the analyzer with extra files; named apart, so a file list never reads as options.</summary>
    internal static Task<ImmutableArray<Diagnostic>> WithFilesAsync(
        DiagnosticAnalyzer analyzer,
        string code,
        (string Path, string Text)[] files,
        params (string Key, string Value)[] options)
    {
        return RunAsync(analyzer, code, DocumentationMode.Diagnose, files, options);
    }

    /// <summary>Runs the analyzer as a project without a documentation file: <c>///</c> is a plain comment.</summary>
    internal static Task<ImmutableArray<Diagnostic>> WithoutDocumentationAsync(
        DiagnosticAnalyzer analyzer,
        string code)
    {
        return RunAsync(analyzer, code, DocumentationMode.None, [], []);
    }

    /// <summary>Runs the analyzer over a snippet that references a second one as a built assembly.</summary>
    internal static Task<ImmutableArray<Diagnostic>> WithReferenceAsync(
        DiagnosticAnalyzer analyzer,
        string code,
        string referenced)
    {
        return RunAsync(analyzer, code, DocumentationMode.Diagnose, [], [], BuildReference(referenced));
    }

    private static Task<ImmutableArray<Diagnostic>> RunAsync(
        DiagnosticAnalyzer analyzer,
        string code,
        DocumentationMode documentation,
        (string Path, string Text)[] files,
        (string Key, string Value)[] options,
        params MetadataReference[] references)
    {
        var parse = new CSharpParseOptions(documentationMode: documentation);
        var compilation = CSharpCompilation.Create("Sample", [CSharpSyntaxTree.ParseText(code, parse)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location), .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                specificDiagnosticOptions: analyzer.SupportedDiagnostics.Select(rule => KeyValuePair.Create(rule.Id, ReportDiagnostic.Warn))));
        var provider = new Provider(new Options(options.ToDictionary(option => option.Key, option => option.Value)));

        var extra = ImmutableArray.CreateRange<AdditionalText>(files.Select(file => new Extra(file.Path, file.Text)));

        return compilation.WithAnalyzers([analyzer], new AnalyzerOptions(extra, provider)).GetAnalyzerDiagnosticsAsync();
    }

    private static MetadataReference BuildReference(string code)
    {
        var compilation = CSharpCompilation.Create("Referenced", [CSharpSyntaxTree.ParseText(code)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);

        return emitted.Success
            ? MetadataReference.CreateFromImage(image.ToArray())
            : throw new InvalidOperationException(string.Join('\n', emitted.Diagnostics));
    }

    private sealed class Extra(string path, string text) : AdditionalText
    {
        public override string Path => path;

        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            return SourceText.From(text);
        }
    }

    private sealed class Provider(AnalyzerConfigOptions options) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions => options;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return options;
        }

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return options;
        }
    }

    private sealed class Options(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value)
        {
            var isSet = values.TryGetValue(key, out var found);
            value = found ?? "";

            return isSet;
        }
    }
}
