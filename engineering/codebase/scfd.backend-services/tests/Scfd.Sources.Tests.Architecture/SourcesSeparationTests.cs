using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using NetArchTest.Rules;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace Scfd.Sources.Tests.Architecture;

/// <summary>
/// Checks the Sources family's layer rules on the built assemblies (engineering/development/sources-family.md): no
/// Sources assembly references SCFD, the contract takes the kernel and Files abstractions, and the aggregates take
/// the Sources contract, the kernel and the be data abstractions. Internals open to the Sources and Collection tests.
/// The type rules are NetArchTest; the assembly-reference and InternalsVisibleTo rules stay in reflection, which is what
/// NetArchTest cannot express. Every WoW.Two.Sdk.Beta.Be.Scfd.Sources.* assembly this tier references is checked, so a
/// new library joins by reference. Scfd.Collection is the Collection family's: it is allowed as a reference (the OLX
/// source builds on it) and its own rule is in Scfd.Collection.Tests.Architecture.
/// </summary>
public sealed class SourcesSeparationTests
{
    private const string FamilyPrefix = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.";
    private const string ContractName = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.Abstractions";
    private const string AggregatesName = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.Aggregates";
    private const string CollectionName = "WoW.Two.Sdk.Beta.Be.Scfd.Collection";
    private const string KernelName = "WoW.Two.Sdk.Beta.Be.Abstractions";
    private const string FilesAbstractionsName = "WoW.Two.Sdk.Beta.Be.Files.Abstractions";
    private const string SocialMediaAbstractionsName = "WoW.Two.Sdk.Beta.Be.SocialMedia.Abstractions";
    private const string DataAbstractionsName = "WoW.Two.Sdk.Beta.Be.Data.Abstractions";
    // The SCFD names: its packages and adapters (WoW.Two.Sdk.Beta.Be.Scfd*), its test tiers (Scfd.Tests.*,
    // ScfdAdapters.Tests.*, ScfdSources.Tests.*) and its hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoW.Two.Sdk.Beta.Be.Scfd", "Scfd"];
    // The family's own test tiers share the Scfd prefix: Scfd.Sources.Tests.* and Scfd.Collection.Tests.*.
    private static readonly string[] FamilyTestPrefixes = ["Scfd.Sources.Tests.", "Scfd.Collection.Tests."];
    // The framework, DI, options and ORM namespaces the contract and the aggregates must not use.
    private static readonly string[] FrameworkNamespaces = ["Microsoft", "Npgsql"];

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
    public void Contract_ShouldReferenceOnlyTheKernelTheFilesAbstractionsTheSocialMediaAbstractionsAndTheRuntime() =>
        OtherReferences(ContractName, KernelName, FilesAbstractionsName, SocialMediaAbstractionsName)
            .Should().BeEmpty("the Sources contract takes no aggregates, framework reference, third-party package, DI or options");

    [Fact]
    public void AggregatesAndContract_ShouldKeepEveryPublicTypeUnderTheSourcesNamespace()
    {
        var result = Types.InAssemblies(ContractAndAggregates())
            .That().ArePublic()
            .Should().ResideInNamespaceStartingWith(FamilyPrefix.TrimEnd('.'))
            .GetResult();

        Failing(result).Should().BeEmpty();
    }

    [Fact]
    public void AggregatesAndContract_ShouldNotUseFrameworkDiOptionsOrOrmTypes()
    {
        var result = Types.InAssemblies(ContractAndAggregates())
            .ShouldNot().HaveDependencyOnAny(FrameworkNamespaces)
            .GetResult();

        Failing(result).Should().BeEmpty("the Sources aggregates and contract take no framework, DI, options or ORM type");
    }

    [Fact]
    public void Contract_ShouldNotDependOnTheAggregates()
    {
        var result = Types.InAssembly(FamilyAssemblies().Single(assembly => assembly.GetName().Name == ContractName))
            .ShouldNot().HaveDependencyOn("WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities")
            .GetResult();

        Failing(result).Should().BeEmpty("the Sources aggregates take the contract, never the other way round");
    }

    [Fact]
    public void FamilyAssemblies_ShouldOpenInternalsToTheFamilyTestsOnly()
    {
        foreach (var assembly in FamilyAssemblies())
        {
            var friends = assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
                .Select(attribute => attribute.AssemblyName)
                .Where(name => !FamilyTestPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

            friends.Should().BeEmpty($"{assembly.GetName().Name} opens its internals to Scfd.Sources.Tests.* and Scfd.Collection.Tests.* only");
        }
    }

    /// <summary>Lists every type a rule rejected, so one failure shows the whole set.</summary>
    private static IReadOnlyList<string> Failing(TestResult result) =>
        result.FailingTypeNames?.ToList() ?? [];

    private static IReadOnlyList<Assembly> ContractAndAggregates() =>
        FamilyAssemblies().Where(assembly => assembly.GetName().Name is AggregatesName or ContractName).ToList();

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
