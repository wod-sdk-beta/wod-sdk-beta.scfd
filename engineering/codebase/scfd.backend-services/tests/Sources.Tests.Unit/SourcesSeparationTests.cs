using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace Sources.Tests.Unit;

/// <summary>
/// Checks the Sources family's layer rules on the built assemblies (engineering/development/sources-family.md): no
/// Sources assembly references SCFD, the contract takes the kernel alone, the aggregates take the contract, the kernel
/// and the be data abstractions, and internals open to Sources.Tests.* only.
/// Every WoW.Two.Sdk.Beta.Be.Scfd.Sources.* assembly this tier references is checked, so a new library joins by reference.
/// </summary>
public sealed class SourcesSeparationTests
{
    private const string FamilyPrefix = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.";
    private const string ContractName = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.Abstractions";
    private const string AggregatesName = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.Aggregates";
    private const string CollectionName = "WoW.Two.Sdk.Beta.Be.Scfd.Collection";
    private const string KernelName = "WoW.Two.Sdk.Beta.Be.Abstractions";
    private const string DataAbstractionsName = "WoW.Two.Sdk.Beta.Be.Data.Abstractions";
    // The SCFD names: its packages and adapters (WoW.Two.Sdk.Beta.Be.Scfd*), its test tiers (Scfd.Tests.*,
    // ScfdAdapters.Tests.*, ScfdSources.Tests.*) and its hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoW.Two.Sdk.Beta.Be.Scfd", "Scfd"];

    [Fact]
    public void Family_ShouldIncludeTheAggregatesAndTheContract()
    {
        FamilyAssemblies().Select(assembly => assembly.GetName().Name).Should().Contain([AggregatesName, ContractName]);
        typeof(Capture).Assembly.GetName().Name.Should().Be(ContractName);
    }

    [Fact]
    public void FamilyAssemblies_ShouldReferenceNoScfdAssembly()
    {
        foreach (var assembly in FamilyAssemblies().Append(typeof(SourcesSeparationTests).Assembly))
        {
            var scfd = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? "")
                .Where(name => ScfdPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
                .Where(name => !name.StartsWith(FamilyPrefix, StringComparison.Ordinal) && name != CollectionName);

            scfd.Should().BeEmpty($"{assembly.GetName().Name} belongs to the registry-neutral Sources family");
        }
    }

    [Fact]
    public void Aggregates_ShouldReferenceTheContractTheKernelTheDataAbstractionsAndTheRuntimeAlone() =>
        OtherReferences(AggregatesName, ContractName, KernelName, DataAbstractionsName)
            .Should().BeEmpty("the Sources aggregates take no framework reference, third-party package, DI or ORM");

    [Fact]
    public void Contract_ShouldReferenceTheKernelAndTheRuntimeAlone() =>
        OtherReferences(ContractName, KernelName)
            .Should().BeEmpty("the Sources contract takes no aggregates, framework reference, third-party package, DI or options");

    [Fact]
    public void AggregatesAndContract_ShouldKeepEveryPublicTypeUnderTheSourcesNamespace()
    {
        FamilyAssemblies()
            .Where(assembly => assembly.GetName().Name is AggregatesName or ContractName)
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.Namespace is null || !type.Namespace.StartsWith(FamilyPrefix, StringComparison.Ordinal))
            .Select(type => type.FullName)
            .Should().BeEmpty();
    }

    [Fact]
    public void FamilyAssemblies_ShouldOpenInternalsToSourcesTestsOnly()
    {
        foreach (var assembly in FamilyAssemblies())
        {
            var friends = assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
                .Select(attribute => attribute.AssemblyName)
                .Where(name => !name.StartsWith("Sources.Tests.", StringComparison.Ordinal));

            friends.Should().BeEmpty($"{assembly.GetName().Name} opens its internals to Sources.Tests.* only");
        }
    }

    /// <summary>Reads what a family assembly references beyond the allowed names and the runtime.</summary>
    private static IReadOnlyList<string> OtherReferences(string assemblyName, params string[] allowed) =>
        FamilyAssemblies().Single(assembly => assembly.GetName().Name == assemblyName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => !allowed.Contains(name) && name != "netstandard" && name != "mscorlib"
                && !name.StartsWith("System", StringComparison.Ordinal))
            .ToList();

    private static IReadOnlyList<Assembly> FamilyAssemblies() =>
        Directory.EnumerateFiles(AppContext.BaseDirectory, FamilyPrefix + "*.dll")
            .Concat(Directory.EnumerateFiles(AppContext.BaseDirectory, CollectionName + ".dll"))
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
}
