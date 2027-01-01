using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that doc comments keep the comments-to-docs budget: one line per tag, 120 characters per line.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DocumentationBudgetAnalyzer : DiagnosticAnalyzer
{
    private const int MaxLineLength = 120;

    private static readonly string[] BudgetTags = ["summary", "remarks", "param", "returns", "typeparam", "exception", "value"];

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODDOC002",
        title: "Doc comments keep the budget",
        messageFormat: "Doc comment over budget: {0}; keep each tag on one line of at most 120 characters (comments-to-docs.md)",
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
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    // A project without a documentation file parses `///` lines as plain comments, so the check reads lines, not XML.
    private static void AnalyzeTree(SyntaxTreeAnalysisContext context)
    {
        var text = context.Tree.GetText(context.CancellationToken);

        foreach (var trivia in context.Tree.GetRoot(context.CancellationToken).DescendantTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) && !trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
                continue;

            var lastPosition = Math.Max(trivia.FullSpan.Start, trivia.FullSpan.End - 1);
            var first = text.Lines.GetLineFromPosition(trivia.FullSpan.Start).LineNumber;
            var last = text.Lines.GetLineFromPosition(lastPosition).LineNumber;

            for (var number = first; number <= last; number++)
            {
                var line = text.Lines[number];
                var content = text.ToString(line.Span).Trim();

                // Four slashes or more are a plain comment, such as a divider.
                if (!content.StartsWith("///", StringComparison.Ordinal) || content.StartsWith("////", StringComparison.Ordinal))
                    continue;

                var body = content[3..].Trim();
                var length = CountCodePoints(body);

                if (FindUnclosedTag(body) is { } tag)
                    Report(context, text, line, $"<{tag}> spans lines");
                else if (length > MaxLineLength)
                    Report(context, text, line, $"{length} characters");
            }
        }
    }

    private static string? FindUnclosedTag(string body)
    {
        if (body.Length < 2 || body[0] != '<')
            return null;

        var end = 1;

        while (end < body.Length && (char.IsLetterOrDigit(body[end]) || body[end] == '_'))
            end++;

        var tag = body[1..end];
        // The tag's own end, not the line's: a line that spreads can end in <see cref="X" />.
        var close = body.IndexOf('>');

        return BudgetTags.Contains(tag) && !body.Contains($"</{tag}>") && (close < 0 || body[close - 1] != '/')
            ? tag
            : null;
    }

    private static int CountCodePoints(string value)
    {
        return value.Count(character => !char.IsLowSurrogate(character));
    }

    private static void Report(
        SyntaxTreeAnalysisContext context,
        SourceText text,
        TextLine line,
        string reason)
    {
        var raw = text.ToString(line.Span);
        var start = line.Start + (raw.Length - raw.TrimStart().Length);
        var location = Location.Create(context.Tree, TextSpan.FromBounds(start, Math.Max(start, line.End)));

        context.ReportDiagnostic(Diagnostic.Create(Rule, location, reason));
    }
}
