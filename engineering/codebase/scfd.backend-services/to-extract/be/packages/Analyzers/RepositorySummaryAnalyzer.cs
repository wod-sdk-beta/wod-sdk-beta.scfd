using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that a repository's summary starts with 'Accesses' (repository.md § Summary).</summary>
/// <remarks>What it reads and what it passes stand in this project's README.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RepositorySummaryAnalyzer : DiagnosticAnalyzer
{
    private const string Suffix = "Repository";

    // The tag with its content, up to the closing tag or, where none closes it, to the end of the comment.
    private static readonly Regex SummaryTag = new(
        @"<summary\b[^>]*?(?:/>|>(?<content>.*?)(?:</summary>|\z))",
        RegexOptions.Singleline);

    private static readonly Regex Opening = new(@"^Accesses\b");

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODDOC003",
        title: "A repository's summary starts with 'Accesses'",
        messageFormat: "'{0}' is a repository; start its summary with 'Accesses' (repository.md § Summary)",
        category: "Documentation",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: false);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.ClassDeclaration,
            SyntaxKind.InterfaceDeclaration,
            SyntaxKind.RecordDeclaration);
    }

    /// <summary>The summary of a repository declaration that has one of its own and does not start it right.</summary>
    internal static SummaryModel? Read(TypeDeclarationSyntax type, SourceText text)
    {
        if (!type.Identifier.ValueText.EndsWith(Suffix, StringComparison.Ordinal))
            return null;

        var lines = ReadDocLines(type, text).ToList();
        var comment = string.Join('\n', lines.Select(line => line.Body));
        var match = SummaryTag.Match(comment);

        if (!match.Success)
            return null;

        var words = match.Groups["content"].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var content = string.Join(' ', words);

        // An inherited summary is not the type's own.
        if (content.StartsWith("<inheritdoc", StringComparison.Ordinal) || Opening.IsMatch(content))
            return null;

        var (start, end) = lines[comment[..match.Index].Count(character => character == '\n')].Tag;

        return new SummaryModel(content, TextSpan.FromBounds(start, end));
    }

    // A project without a documentation file parses `///` lines as plain comments, so the check reads lines, not XML.
    private static IEnumerable<(string Body, (int Start, int End) Tag)> ReadDocLines(
        TypeDeclarationSyntax type,
        SourceText text)
    {
        foreach (var trivia in type.GetLeadingTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                && !trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
                continue;

            var first = text.Lines.GetLineFromPosition(trivia.FullSpan.Start).LineNumber;
            var end = Math.Max(trivia.FullSpan.Start, trivia.FullSpan.End - 1);
            var last = text.Lines.GetLineFromPosition(end).LineNumber;

            for (var number = first; number <= last; number++)
            {
                var line = text.Lines[number];
                var raw = text.ToString(line.Span);
                var content = raw.Trim();

                // Four slashes or more are a plain comment, such as a divider.
                if (!content.StartsWith("///", StringComparison.Ordinal)
                    || content.StartsWith("////", StringComparison.Ordinal))
                    continue;

                var tag = raw.IndexOf("<summary", StringComparison.Ordinal);

                yield return (content[3..].Trim(), (line.Start + Math.Max(0, tag), line.End));
            }
        }
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var type = (TypeDeclarationSyntax)context.Node;

        if (Read(type, type.SyntaxTree.GetText(context.CancellationToken)) is not { } model)
            return;

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            Location.Create(type.SyntaxTree, model.Tag),
            type.Identifier.ValueText));
    }

    /// <summary>Represents a summary that breaks the rule, with the place of its opening tag.</summary>
    internal sealed record SummaryModel(string Content, TextSpan Tag);
}
