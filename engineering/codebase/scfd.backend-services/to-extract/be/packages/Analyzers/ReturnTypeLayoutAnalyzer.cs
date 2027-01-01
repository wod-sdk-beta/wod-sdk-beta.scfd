using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that a long or multi-line return type takes one type argument or tuple element per line.</summary>
/// <remarks>The shape it asks for and what it passes stand in this project's README.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReturnTypeLayoutAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The indent of a type argument under its member.</summary>
    internal const string ItemIndent = "    ";

    private const int MaxLineLength = 120;

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODFMT002",
        title: "A long return type takes one type argument per line",
        messageFormat: "'{0}' {1}; end the first line at '{2}', put each {3} on its own line "
            + "and start the next with '{4} {0}('",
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
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.LocalFunctionStatement,
            SyntaxKind.DelegateDeclaration);
    }

    /// <summary>The parts of a declaration the layout reads; null for a declaration the rule does not cover.</summary>
    internal static ReturnTypeModel? Read(SyntaxNode declaration)
    {
        var (returnType, name, typeParameters, parameters, modifiers, keyword) = declaration switch
        {
            MethodDeclarationSyntax method => (method.ReturnType, method.Identifier,
                method.TypeParameterList, method.ParameterList, method.Modifiers, default(SyntaxToken)),
            LocalFunctionStatementSyntax function => (function.ReturnType, function.Identifier,
                function.TypeParameterList, function.ParameterList, function.Modifiers, default(SyntaxToken)),
            DelegateDeclarationSyntax type => (type.ReturnType, type.Identifier,
                type.TypeParameterList, type.ParameterList, type.Modifiers, type.DelegateKeyword),
            _ => default,
        };

        if (returnType is null || FindList(returnType) is not var (open, items, separators, close))
            return null;

        var start = modifiers.Count > 0 ? modifiers[0]
            : keyword.IsKind(SyntaxKind.DelegateKeyword) ? keyword
            : returnType.GetFirstToken();

        if (HoldsMoreThanSpace(declaration, start, parameters.OpenParenToken))
            return null;

        return new ReturnTypeModel(
            declaration,
            name,
            returnType,
            start,
            open,
            items,
            separators,
            close,
            typeParameters?.GreaterThanToken ?? name,
            parameters.OpenParenToken);
    }

    /// <summary>Whether the return type spans lines, or its line up to the member's '(' runs over the limit.</summary>
    internal static bool Applies(ReturnTypeModel model, SourceText text)
    {
        return SpansLines(model, text) || HeadLength(model, text) > MaxLineLength;
    }

    /// <summary>Whether the opening ends a line, each item takes one line and the closing starts the last.</summary>
    internal static bool IsLaidOut(ReturnTypeModel model, SourceText text)
    {
        var number = LineOf(text, model.Open.SpanStart);

        if (LineOf(text, model.MemberStart.SpanStart) != number)
            return false;

        var indent = IndentOf(model.MemberStart, text);

        for (var index = 0; index < model.Items.Length; index++)
        {
            var item = model.Items[index];
            number++;

            if (!StartsLine(text, item.SpanStart, number, indent + ItemIndent) || LineOf(text, item.Span.End) != number)
                return false;

            if (index < model.Separators.Length && LineOf(text, model.Separators[index].SpanStart) != number)
                return false;
        }

        number++;

        return StartsLine(text, model.Close.SpanStart, number, indent)
            && IsUnbroken(model)
            && LineOf(text, model.OpenParen.SpanStart) == number;
    }

    /// <summary>The leading whitespace of the line a token stands on.</summary>
    internal static string IndentOf(SyntaxToken token, SourceText text)
    {
        var line = text.ToString(text.Lines.GetLineFromPosition(token.SpanStart).Span);

        return line[..(line.Length - line.TrimStart().Length)];
    }

    // The list the shape breaks: the first with 2 items or more, else the deepest one a single argument leads to.
    private static (
        SyntaxToken Open,
        SyntaxNode[] Items,
        SyntaxToken[] Separators,
        SyntaxToken Close
    )? FindList(TypeSyntax type)
    {
        switch (type)
        {
            case GenericNameSyntax generic:
                var arguments = generic.TypeArgumentList.Arguments;

                if (arguments.Count == 1 && FindList(arguments[0]) is { } inner)
                    return inner;

                return (generic.TypeArgumentList.LessThanToken, [.. arguments], [.. arguments.GetSeparators()],
                    generic.TypeArgumentList.GreaterThanToken);
            case TupleTypeSyntax tuple:
                var elements = tuple.Elements;

                return (tuple.OpenParenToken, [.. elements], [.. elements.GetSeparators()], tuple.CloseParenToken);
            case NullableTypeSyntax nullable:
                return FindList(nullable.ElementType);
            case ArrayTypeSyntax array:
                return FindList(array.ElementType);
            case PointerTypeSyntax pointer:
                return FindList(pointer.ElementType);
            case RefTypeSyntax reference:
                return FindList(reference.Type);
            case QualifiedNameSyntax qualified:
                return FindList(qualified.Right) ?? FindList(qualified.Left);
            case AliasQualifiedNameSyntax aliased:
                return FindList(aliased.Name);
            default:
                return null;
        }
    }

    // A comment, a preprocessor line or a syntax error from the member's start to its '(': nothing is guessed there.
    private static bool HoldsMoreThanSpace(
        SyntaxNode declaration,
        SyntaxToken first,
        SyntaxToken last)
    {
        foreach (var token in declaration.DescendantTokens())
        {
            if (token.SpanStart < first.SpanStart || token.SpanStart > last.SpanStart)
                continue;

            if (token.IsMissing
                || (token != first && !IsSpace(token.LeadingTrivia))
                || (token != last && !IsSpace(token.TrailingTrivia)))
                return true;
        }

        return false;
    }

    private static bool IsSpace(SyntaxTriviaList trivia)
    {
        return trivia.All(
            piece => piece.IsKind(SyntaxKind.WhitespaceTrivia) || piece.IsKind(SyntaxKind.EndOfLineTrivia));
    }

    private static bool SpansLines(ReturnTypeModel model, SourceText text)
    {
        return LineOf(text, model.ReturnType.SpanStart) != LineOf(text, model.ReturnType.Span.End);
    }

    // The return type's line up to the member's '('; where the name or the '(' stands lower, up to what is on the line.
    private static int HeadLength(ReturnTypeModel model, SourceText text)
    {
        var line = text.Lines.GetLineFromPosition(model.ReturnType.SpanStart);

        var end = LineOf(text, model.OpenParen.SpanStart) == line.LineNumber ? model.OpenParen.Span.End
            : LineOf(text, model.NameEnd.SpanStart) == line.LineNumber ? model.NameEnd.Span.End
            : model.ReturnType.Span.End;

        return end - line.Start;
    }

    private static bool StartsLine(
        SourceText text,
        int position,
        int number,
        string indent)
    {
        if (number >= text.Lines.Count)
            return false;

        var start = text.Lines[number].Start;

        return position == start + indent.Length && text.ToString(new TextSpan(start, indent.Length)) == indent;
    }

    // The closing brackets, with any '?' or '[]' among them, stand as one run.
    private static bool IsUnbroken(ReturnTypeModel model)
    {
        var last = model.ReturnType.GetLastToken();

        for (var token = model.Close; token != last; token = token.GetNextToken())
        {
            if (token.Span.End != token.GetNextToken().SpanStart)
                return false;
        }

        return true;
    }

    private static int LineOf(SourceText text, int position)
    {
        return text.Lines.GetLineFromPosition(position).LineNumber;
    }

    private static string Join(SyntaxToken first, SyntaxToken last)
    {
        var joined = first.Text;

        for (var token = first; token != last;)
        {
            var space = token.IsKind(SyntaxKind.RefKeyword) || token.IsKind(SyntaxKind.ReadOnlyKeyword) ? " " : "";
            token = token.GetNextToken();
            joined += space + token.Text;
        }

        return joined;
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var text = context.Node.SyntaxTree.GetText(context.CancellationToken);

        if (Read(context.Node) is not { } model || !Applies(model, text) || IsLaidOut(model, text))
            return;

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            model.ReturnType.GetLocation(),
            model.Name.ValueText,
            SpansLines(model, text)
                ? "has a return type over several lines in another shape"
                : $"has {HeadLength(model, text)} characters up to its '('",
            Join(model.ReturnType.GetFirstToken(), model.Open),
            model.Open.IsKind(SyntaxKind.OpenParenToken) ? "tuple element" : "type argument",
            Join(model.Close, model.ReturnType.GetLastToken())));
    }

    /// <summary>Represents the parts of a declaration whose return type has a list to break.</summary>
    internal sealed record ReturnTypeModel(
        SyntaxNode Declaration,
        SyntaxToken Name,
        TypeSyntax ReturnType,
        SyntaxToken MemberStart,
        SyntaxToken Open,
        SyntaxNode[] Items,
        SyntaxToken[] Separators,
        SyntaxToken Close,
        SyntaxToken NameEnd,
        SyntaxToken OpenParen);
}
