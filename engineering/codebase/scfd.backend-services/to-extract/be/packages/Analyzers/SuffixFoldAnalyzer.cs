using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that a type name does not end in a suffix whose role another suffix owns (constructs.md § Folds).</summary>
/// <remarks>Names a repo keeps are listed in <c>SuffixFoldAllowed.txt</c>; see this project's README.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuffixFoldAnalyzer : DiagnosticAnalyzer
{
    private const string AllowedFile = "SuffixFoldAllowed.txt";
    private const string HostedService = "HostedService";

    // A longer suffix stands before a shorter one it ends with.
    private static readonly (string Suffix, string Canonical)[] Folds =
    [
        (HostedService, "BackgroundService"), ("Store", "Repository"), ("Gateway", "Broker"), ("Provider", "Service"),
        ("Node", "PipelineStep"), ("Encryptor", "Cipher"), ("Mapping", "Mapper"), ("Profile", "Mapper or Spec"),
        ("Normalizer", "Mapper"), ("Map", "Mapper"), ("Resolver", "Mapper, Broker or Service"), ("Emitter", "Renderer"),
        ("Source", "Generator or Broker"), ("Observer", "Handler, BackgroundService, Service or Interceptor"),
        ("Scheduler", "BackgroundService or Service"), ("Keeper", "Service"), ("Behavior", "Interceptor"), ("Filter", "Interceptor"),
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODNAME001",
        title: "Type names do not end in a folded suffix",
        messageFormat: "'{0}' ends in the folded suffix '{1}'; name the role {2} (constructs.md § Folds)",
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
        context.RegisterCompilationStartAction(start =>
        {
            var allowed = ReadAllowed(start.Options.AdditionalFiles, start.CancellationToken);
            start.RegisterSymbolAction(symbol => AnalyzeType(symbol, allowed), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, string[] allowed)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        if (type.IsImplicitlyDeclared || type.Locations.FirstOrDefault(location => location.IsInSource) is not { } declaration)
            return;

        foreach (var (suffix, canonical) in Folds)
        {
            if (!type.Name.EndsWith(suffix, StringComparison.Ordinal))
                continue;

            if (!IsThirdPartyName(type, suffix) && !allowed.Any(entry => Allows(entry, type.Name)))
                context.ReportDiagnostic(Diagnostic.Create(Rule, declaration, type.Name, suffix, canonical));

            return;
        }
    }

    // A type that extends or implements a framework type keeps that type's word: a TimeProvider stays a provider.
    private static bool IsThirdPartyName(INamedTypeSymbol type, string suffix)
    {
        // Every hosted service implements IHostedService, so its word would never be reported.
        if (suffix == HostedService)
            return false;

        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
            if (Gives(parent, suffix))
                return true;

        return type.AllInterfaces.Any(contract => Gives(contract, suffix));
    }

    private static bool Gives(INamedTypeSymbol parent, string suffix)
    {
        return parent.Name.EndsWith(suffix, StringComparison.Ordinal)
            && parent.ContainingNamespace.ToDisplayString().Split('.')[0] is "System" or "Microsoft";
    }

    // One name a line, "*" before a name to pass every type that ends in it; "#" starts a comment line.
    private static string[] ReadAllowed(ImmutableArray<AdditionalText> files, CancellationToken cancellationToken)
    {
        return
        [
            .. files.Where(file => Path.GetFileName(file.Path) == AllowedFile)
                .SelectMany(file => file.GetText(cancellationToken)?.Lines ?? Enumerable.Empty<TextLine>())
                .Select(line => line.ToString().Trim())
                .Where(entry => entry.Length > 0 && entry[0] != '#'),
        ];
    }

    private static bool Allows(string entry, string name)
    {
        return entry[0] == '*' ? name.EndsWith(entry.Substring(1), StringComparison.Ordinal) : entry == name;
    }
}
