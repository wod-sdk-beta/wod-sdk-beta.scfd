using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace Sources.Tests.Unit;

/// <summary>
/// Checks the Sources family's layer rules on the built assemblies (engineering/development/sources-family.md): no
/// Sources assembly references SCFD, the contract takes the kernel alone, and internals open to Sources.Tests.* only.
/// Every WoW.Two.Sdk.Beta.Be.Sources.* assembly this tier references is checked, so a new library joins by reference.
/// </summary>
public sealed class SourcesSeparationTests
{
    private const string FamilyPrefix = "WoW.Two.Sdk.Beta.Be.Sources.";
    private const string ContractName = "WoW.Two.Sdk.Beta.Be.Sources.Abstractions";
    private const string KernelName = "WoW.Two.Sdk.Beta.Be.Abstractions";
    // The SCFD names: its packages and adapters (WoW.Two.Sdk.Beta.Be.Harvest*), its test tiers (Harvest.Tests.*,
    // HarvestAdapters.Tests.*, HarvestSources.Tests.*) and its hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoW.Two.Sdk.Beta.Be.Harvest", "Harvest", "SCFD."];

    [Fact]
    public void Family_ShouldIncludeTheContract()
    {
        FamilyAssemblies().Select(assembly => assembly.GetName().Name).Should().Contain(ContractName);
        typeof(Capture).Assembly.GetName().Name.Should().Be(ContractName);
    }

    [Fact]
    public void FamilyAssemblies_ShouldReferenceNoScfdAssembly()
    {
        foreach (var assembly in FamilyAssemblies().Append(typeof(SourcesSeparationTests).Assembly))
        {
            var scfd = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? "")
                .Where(name => ScfdPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

            scfd.Should().BeEmpty($"{assembly.GetName().Name} belongs to the registry-neutral Sources family");
        }
    }

    [Fact]
    public void Contract_ShouldReferenceTheKernelAndTheRuntimeAlone()
    {
        var contract = FamilyAssemblies().Single(assembly => assembly.GetName().Name == ContractName);

        var others = contract.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => name != KernelName && name != "netstandard" && name != "mscorlib"
                && !name.StartsWith("System", StringComparison.Ordinal));

        others.Should().BeEmpty("the Sources contract takes no framework reference, third-party package, DI or options");
    }

    [Fact]
    public void Contract_ShouldKeepEveryPublicTypeUnderTheSourcesNamespace()
    {
        var contract = FamilyAssemblies().Single(assembly => assembly.GetName().Name == ContractName);

        contract.GetExportedTypes()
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

    private static IReadOnlyList<Assembly> FamilyAssemblies() =>
        Directory.EnumerateFiles(AppContext.BaseDirectory, FamilyPrefix + "*.dll")
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
}
