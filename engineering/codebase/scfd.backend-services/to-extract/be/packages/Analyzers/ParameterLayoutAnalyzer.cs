using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that declared parameters go one per line, or stand on one line when 2 or fewer.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParameterLayoutAnalyzer : DiagnosticAnalyzer
{
    private const int MaxOneLineParameters = 2;

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODFMT001",
        title: "Parameters go one per line",
        messageFormat: "'{0}' declares {1}; {2}",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: false);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ParameterList);
    }

    /// <summary>The name of the member that declares a list; null for a list the rule does not cover.</summary>
    internal static SyntaxToken? FindName(ParameterListSyntax list)
    {
        return list.Parent switch
        {
            MethodDeclarationSyntax method => method.Identifier,
            ConstructorDeclarationSyntax constructor => constructor.Identifier,
            LocalFunctionStatementSyntax function => function.Identifier,
            DelegateDeclarationSyntax declaration => declaration.Identifier,
            ClassDeclarationSyntax type => type.Identifier,
            StructDeclarationSyntax type => type.Identifier,
            RecordDeclarationSyntax type => type.Identifier,
            _ => null,
        };
    }

    /// <summary>Whether at most 2 parameters stand on one line with both parentheses, or each takes its own line.</summary>
    internal static bool IsLaidOut(ParameterListSyntax list, SourceText text)
    {
        return list.Parameters.Count == 0
            || (list.Parameters.Count <= MaxOneLineParameters
                && LineOf(text, list.OpenParenToken.SpanStart) == LineOf(text, list.CloseParenToken.SpanStart))
            || IsOnePerLine(list.OpenParenToken, list.Parameters, text);
    }

    /// <summary>Whether every item starts on a line of its own, the first on a line after the opening token.</summary>
    internal static bool IsOnePerLine(
        SyntaxToken open,
        IEnumerable<SyntaxNode> items,
        SourceText text)
    {
        var takenLine = LineOf(text, open.SpanStart);

        foreach (var item in items)
        {
            if (LineOf(text, item.SpanStart) <= takenLine)
                return false;

            takenLine = LineOf(text, item.Span.End);
        }

        return true;
    }

    private static int LineOf(SourceText text, int position)
    {
        return text.Lines.GetLineFromPosition(position).LineNumber;
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var list = (ParameterListSyntax)context.Node;

        if (FindName(list) is not { } name || IsLaidOut(list, list.SyntaxTree.GetText(context.CancellationToken)))
            return;

        var count = list.Parameters.Count;
        var fix = count > MaxOneLineParameters
            ? "put each on its own line"
            : "keep the list on one line, or each parameter on its own";

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            list.OpenParenToken.GetLocation(),
            name.ValueText,
            count == 1 ? "1 parameter" : $"{count} parameters",
            fix));
    }
}
