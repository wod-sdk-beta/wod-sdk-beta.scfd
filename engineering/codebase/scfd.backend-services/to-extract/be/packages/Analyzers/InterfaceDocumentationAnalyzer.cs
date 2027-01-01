using System.Collections.Immutable;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WoD.Sdk.Beta.Be.Analyzers;

/// <summary>Checks that interface implementations inherit their docs, where RequireInheritdoc is true.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InterfaceDocumentationAnalyzer : DiagnosticAnalyzer
{
    private const string GateProperty = "build_property.RequireInheritdoc";

    private static readonly DiagnosticDescriptor Rule = new(
        id: "WODDOC001",
        title: "Interface implementations require inherited documentation",
        messageFormat: "Document interface implementation '{0}' with a root-level <inheritdoc />",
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
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(GateProperty, out var gate)
                && string.Equals(gate, "true", StringComparison.OrdinalIgnoreCase))
                start.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        if (context.Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } type
            || type.AllInterfaces.IsEmpty)
            return;

        var implementations = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        foreach (var contract in type.AllInterfaces.SelectMany(interfaceType => interfaceType.GetMembers()))
        {
            if (contract is not (IPropertySymbol or IEventSymbol
                or IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.UserDefinedOperator or MethodKind.Conversion }))
                continue;

            var implementation = type.FindImplementationForInterfaceMember(contract);

            if (implementation is null || implementation.IsImplicitlyDeclared || IsPositional(implementation)
                || !SymbolEqualityComparer.Default.Equals(implementation.ContainingType, type)
                || !implementations.Add(implementation))
                continue;

            if (implementation.Locations.FirstOrDefault(location => location.IsInSource) is { } declaration
                && !HasInheritdoc(implementation, context.CancellationToken))
                context.ReportDiagnostic(Diagnostic.Create(Rule, declaration, implementation.Name));
        }
    }

    // A positional record's property is declared by its parameter, where no doc of its own fits.
    private static bool IsPositional(ISymbol member)
    {
        return member is IPropertySymbol property
            && property.ContainingType.InstanceConstructors.Any(constructor => constructor.Parameters.Any(parameter =>
                parameter.Locations.Any(location => location.IsInSource && property.Locations.Contains(location))));
    }

    private static bool HasInheritdoc(ISymbol member, CancellationToken cancellationToken)
    {
        var documentation = member.GetDocumentationCommentXml(cancellationToken: cancellationToken);

        if (string.IsNullOrWhiteSpace(documentation))
            return false;

        try
        {
            return XElement.Parse(documentation).Element("inheritdoc") is not null;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
