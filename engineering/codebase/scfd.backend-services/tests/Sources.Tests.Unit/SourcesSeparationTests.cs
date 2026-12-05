using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace Sources.Tests.Unit;

/// <summary>
/// Checks the Sources family's layer rules on the built assemblies (engineering/development/sources-family.md): no
/// Sources assembly references SCFD, the domain takes the kernel and the be data abstractions, the contract takes the
/// kernel and the domain, and internals open to Sources.Tests.* only.
/// Every WoW.Two.Sdk.Beta.Be.Sources.* assembly this tier references is checked, so a new library joins by reference.
/// </summary>
public sealed class SourcesSeparationTests
{
    private const string FamilyPrefix = "WoW.Two.Sdk.Beta.Be.Sources.";
    private const string ContractName = "WoW.Two.Sdk.Beta.Be.Sources.Abstractions";
    private const string DomainName = "WoW.Two.Sdk.Beta.Be.Sources.Domain";
    private const string KernelName = "WoW.Two.Sdk.Beta.Be.Abstractions";
    private const string DataAbstractionsName = "WoW.Two.Sdk.Beta.Be.Data.Abstractions";
    // The SCFD names: its packages and adapters (WoW.Two.Sdk.Beta.Be.Scfd*), its test tiers (Scfd.Tests.*,
    // ScfdAdapters.Tests.*, ScfdSources.Tests.*) and its hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoW.Two.Sdk.Beta.Be.Scfd", "Scfd"];

    [Fact]
    public void Family_ShouldIncludeTheDomainAndTheContract()
    {
        FamilyAssemblies().Select(assembly => assembly.GetName().Name).Should().Contain([DomainName, ContractName]);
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
    public void Domain_ShouldReferenceTheKernelTheDataAbstractionsAndTheRuntimeAlone() =>
        OtherReferences(DomainName, KernelName, DataAbstractionsName)
            .Should().BeEmpty("the Sources domain takes no framework reference, third-party package, DI or ORM");

    [Fact]
    public void Contract_ShouldReferenceTheKernelTheDomainAndTheRuntimeAlone() =>
        OtherReferences(ContractName, KernelName, DomainName)
            .Should().BeEmpty("the Sources contract takes no framework reference, third-party package, DI or options");

    [Fact]
    public void DomainAndContract_ShouldKeepEveryPublicTypeUnderTheSourcesNamespace()
    {
        FamilyAssemblies()
            .Where(assembly => assembly.GetName().Name is DomainName or ContractName)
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
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
}
