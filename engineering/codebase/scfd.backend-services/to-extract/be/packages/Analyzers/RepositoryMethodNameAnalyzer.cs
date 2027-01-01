using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that a repository's method starts with an accepted verb (repository.md § Method names).</summary>
/// <remarks>What is reported and what is passed stands in this project's README.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RepositoryMethodNameAnalyzer : DiagnosticAnalyzer
{
    private const string Suffix = "Repository";

    private const string BuildVerb = "Build";

    private const string ReadVerb = "Read";

    // Sorted; a new verb is one added word.
    private const string Verbs =
        """
        Acquire Add Advance Append Backfill Begin Bind Build Can Cancel Check Claim Clear Complete Copy Count
        Create Delete Disable Dispose Enable End Ensure Execute Exists Fail Find Finish Flag Get Has Initialize
        Insert Is Keep Lift Lock Log Mark Merge Move Pass Pause Publish Queue Read Rebind Record Redirect
        Refresh Release Renew Replace Repoint Require Resume Roll Run Save Scrub Search Seed Set Settle Should
        Stamp Start Store To Touch Turn Unbind Unmerge Update Upsert Validate Was Write
        """;

    private static readonly ImmutableHashSet<string> AcceptedVerbs =
        Verbs.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToImmutableHashSet(StringComparer.Ordinal);

    // The first word is taken whole, so "Settings" is not "Set".
    private static readonly Regex FirstWord = new("^[A-Z][a-z]*");

    private static readonly Regex SqlOrCommandName = new("(Sql|Command)(Async)?$");

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODNAME003",
        title: "A repository's method starts with an accepted verb",
        messageFormat: "'{0}' {1}; a helper starts 'Validate' for an error, 'To' for a converted value, and only a "
            + "non-public one 'Read' for a database read or 'Build' for SQL or a command (repository.md § Method names)",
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
        context.RegisterSymbolAction(Analyze, SymbolKind.Method);
    }

    private static void Analyze(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;

        // An operator, a constructor, an accessor and an explicit implementation are not Ordinary.
        if (method.MethodKind != MethodKind.Ordinary || method.PartialDefinitionPart is not null || method.IsOverride
            || method.ContainingType.TypeKind is not (TypeKind.Class or TypeKind.Interface)
            || !IsRepository(method.ContainingType) || IsNamedByContract(method))
            return;

        if (ValidateName(method) is { } fault
            && method.Locations.FirstOrDefault(location => location.IsInSource) is { } declaration)
            context.ReportDiagnostic(Diagnostic.Create(Rule, declaration, method.Name, fault));
    }

    private static bool IsRepository(INamedTypeSymbol type)
    {
        return type.Name.EndsWith(Suffix, StringComparison.Ordinal);
    }

    // Another interface fixes the name; a repository interface in source is reported at its own member.
    private static bool IsNamedByContract(IMethodSymbol method)
    {
        return method.ContainingType.AllInterfaces
            .SelectMany(contract => contract.GetMembers(method.Name))
            .Where(member => SymbolEqualityComparer.Default.Equals(
                method.ContainingType.FindImplementationForInterfaceMember(member),
                method))
            .Any(member => !IsRepository(member.ContainingType)
                || member.Locations.Any(location => location.IsInSource));
    }

    // An interface member is public unless it says otherwise.
    private static string? ValidateName(IMethodSymbol method)
    {
        var verb = FirstWord.Match(method.Name).Value;
        var isPublic = method.DeclaredAccessibility == Accessibility.Public;
        var isOfSqlOrCommand = SqlOrCommandName.IsMatch(method.Name);

        // One fault for both, since 'Build' alone or 'Get' alone would leave the name at fault.
        if (isPublic && isOfSqlOrCommand)
            return "is a public operation, so start it with 'Get' for a read or the verb for its write, "
                + "and end it in neither 'Sql' nor 'Command'";

        if (isPublic && verb is ReadVerb or BuildVerb)
            return "is a public operation, so start it with 'Get'";

        if (verb != BuildVerb && isOfSqlOrCommand)
            return $"ends in 'Sql' or 'Command', so start it with '{BuildVerb}'";

        return AcceptedVerbs.Contains(verb)
            ? null
            : "does not start with an accepted verb, so start it with the verb for what it does";
    }
}
