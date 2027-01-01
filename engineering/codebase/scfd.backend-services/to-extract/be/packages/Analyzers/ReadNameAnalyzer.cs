using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that a read is named 'GetAll…' or 'Get…', never 'List…' (data.md § Shared rules).</summary>
/// <remarks>What is reported and what is passed stands in this project's README.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReadNameAnalyzer : DiagnosticAnalyzer
{
    private const string Verb = "List";

    private static readonly string[] RequestSuffixes = ["Query", "Command", "Request"];

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODNAME002",
        title: "Reads are not named 'List'",
        messageFormat: "'{0}' reads with 'List'; name it {1}",
        category: "Naming",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: false);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
            return;

        var suffix = RequestSuffixes.FirstOrDefault(end => type.Name.EndsWith(end, StringComparison.Ordinal));

        if (suffix is not null && (StartsWithVerb(type.Name) || type.Name.EndsWith(Verb + suffix, StringComparison.Ordinal)))
            Report(context, type, $"'{{Domain}}GetAll{suffix}'");
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;

        // An explicit implementation is not Ordinary; a partial method is reported at its definition only.
        if (method.MethodKind != MethodKind.Ordinary || method.PartialDefinitionPart is not null
            || !(method.Name == Verb || StartsWithVerb(method.Name)) || !IsRead(method.ReturnType)
            || method.IsOverride || ImplementsContract(method))
            return;

        Report(context, method, "'GetAll…', or 'Get…' when the name says which ones");
    }

    // "List" before a capital is the verb; "Listing" and "Listen" are other words.
    private static bool StartsWithVerb(string name)
    {
        return name.Length > Verb.Length
            && name.StartsWith(Verb, StringComparison.Ordinal)
            && char.IsUpper(name[Verb.Length]);
    }

    // A task or a sequence; a method that returns anything else keeps its noun name, as a Regex "ListItem" does.
    private static bool IsRead(ITypeSymbol type)
    {
        return type.SpecialType != SpecialType.System_String
            && (IsTask(type) || IsSequence(type) || type.AllInterfaces.Any(IsSequence));
    }

    private static bool IsTask(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { Name: "Task" or "ValueTask" }
            && type.ContainingNamespace.ToDisplayString() == "System.Threading.Tasks";
    }

    private static bool IsSequence(ITypeSymbol type)
    {
        return type.SpecialType == SpecialType.System_Collections_IEnumerable
            || (type is INamedTypeSymbol { Name: "IAsyncEnumerable", Arity: 1 }
                && type.ContainingNamespace.ToDisplayString() == "System.Collections.Generic");
    }

    // The interface's own member is the one reported: an implementation cannot be renamed apart from it.
    private static bool ImplementsContract(IMethodSymbol method)
    {
        return method.ContainingType.AllInterfaces
            .SelectMany(contract => contract.GetMembers(method.Name))
            .Any(member => SymbolEqualityComparer.Default.Equals(
                method.ContainingType.FindImplementationForInterfaceMember(member),
                method));
    }

    private static void Report(
        SymbolAnalysisContext context,
        ISymbol symbol,
        string replacement)
    {
        if (symbol.Locations.FirstOrDefault(location => location.IsInSource) is { } declaration)
            context.ReportDiagnostic(Diagnostic.Create(Rule, declaration, symbol.Name, replacement));
    }
}
