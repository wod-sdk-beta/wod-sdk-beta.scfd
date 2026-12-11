using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using NetArchTest.Rules;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

namespace Eca.Tests.Architecture;

/// <summary>Enforces the ECA contracts' layer rules: they reference the SDK and each other only, never SCFD.</summary>
public sealed class EcaSeparationTests
{
    private const string FamilyPrefix = "WoD.Sdk.Beta.Be.Eca.";
    private const string ContractName = "WoD.Sdk.Beta.Be.Eca.Abstractions";
    private const string AggregatesName = "WoD.Sdk.Beta.Be.Eca.Aggregates";
    // The Collection family is SCFD's and comes after ECA: the ECA contracts know nothing of it.
    private const string CollectionName = "WoD.Sdk.Beta.Be.Scfd.Collection";
    private const string CollectionFamilyPrefix = "WoD.Sdk.Beta.Be.Scfd.Collection.";
    private const string KernelName = "WoD.Sdk.Beta.Be.Abstractions";
    private const string FilesAbstractionsName = "WoD.Sdk.Beta.Be.Files.Abstractions";
    private const string SocialMediaAbstractionsName = "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions";
    private const string DataAbstractionsName = "WoD.Sdk.Beta.Be.Data.Abstractions";
    // OMD (the organization key) and ORE (the URL helpers) come before ECA: the contract takes them, they take nothing of ECA.
    private const string OmdAbstractionsName = "WoD.Sdk.Beta.Be.Omd.Abstractions";
    private const string OreUrlsName = "WoD.Sdk.Beta.Be.Ore.Urls";
    // SCFD names: packages and adapters (WoD.Sdk.Beta.Be.Scfd*), test tiers (Scfd*.Tests.*) and hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoD.Sdk.Beta.Be.Scfd", "Scfd", "SCFD"];
    // The contracts' own test tier: Eca.Tests.*.
    private static readonly string[] FamilyTestPrefixes = ["Eca.Tests."];
    // The framework, DI, options and ORM namespaces the contract and the aggregates must not use.
    private static readonly string[] FrameworkNamespaces = ["Microsoft", "Npgsql"];

    [Fact]
    public void Family_ShouldIncludeTheAggregatesAndTheContract()
    {
        FamilyAssemblies().Select(assembly => assembly.GetName().Name).Should().Contain([AggregatesName, ContractName]);
        typeof(ContentPublisherSpec).Assembly.GetName().Name.Should().Be(ContractName);
    }

    [Fact]
    public void FamilyAssemblies_ShouldReferenceNoScfdAssembly()
    {
        foreach (var assembly in FamilyAssemblies().Append(typeof(EcaSeparationTests).Assembly))
        {
            var scfd = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? "")
                .Where(name => ScfdPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
                .Where(name => !name.StartsWith(FamilyPrefix, StringComparison.Ordinal));

            scfd.Should().BeEmpty($"{assembly.GetName().Name} belongs to the registry-neutral ECA contracts, bound for their own repository");
        }
    }

    [Fact]
    public void Contract_ShouldReferenceNoCollectionAssembly()
    {
        var collection = FamilyAssemblies().Single(assembly => assembly.GetName().Name == ContractName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(IsCollectionFamily);

        collection.Should().BeEmpty("ECA comes before Scfd.Collection, so its contract knows nothing of collection");
    }

    [Fact]
    public void Contract_ShouldNotUseAnyCollectionType()
    {
        var result = Types.InAssembly(FamilyAssemblies().Single(assembly => assembly.GetName().Name == ContractName))
            .ShouldNot().HaveDependencyOn(CollectionName)
            .GetResult();

        Failing(result).Should().BeEmpty("the ECA contract holds no collection seam: publishers, sources and categories only");
    }

    [Fact]
    public void Aggregates_ShouldReferenceTheContractTheKernelTheDataAbstractionsTheSocialMediaAbstractionsTheOmdAbstractionsAndTheRuntimeAlone() =>
        OtherReferences(AggregatesName, ContractName, KernelName, DataAbstractionsName, SocialMediaAbstractionsName, OmdAbstractionsName)
            .Should().BeEmpty("the ECA aggregates take no framework reference, third-party package, DI or ORM");

    [Fact]
    public void Contract_ShouldReferenceOnlyTheKernelTheFilesAbstractionsTheSocialMediaAbstractionsTheOmdAbstractionsTheOreUrlsAndTheRuntime() =>
        OtherReferences(ContractName, KernelName, FilesAbstractionsName, SocialMediaAbstractionsName, OmdAbstractionsName, OreUrlsName)
            .Should().BeEmpty("the ECA contract takes no aggregates, framework reference, third-party package, DI or options");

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

        Failing(result).Should().BeEmpty("the ECA aggregates and contract take no framework, DI, options or ORM type");
    }

    [Fact]
    public void Contract_ShouldNotDependOnTheAggregates()
    {
        var result = Types.InAssembly(FamilyAssemblies().Single(assembly => assembly.GetName().Name == ContractName))
            .ShouldNot().HaveDependencyOn("WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities")
            .GetResult();

        Failing(result).Should().BeEmpty("the ECA aggregates take the contract, never the other way round");
    }

    [Fact]
    public void FamilyAssemblies_ShouldOpenInternalsToTheFamilyTestsOnly()
    {
        foreach (var assembly in FamilyAssemblies())
        {
            var friends = assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
                .Select(attribute => attribute.AssemblyName)
                .Where(name => !FamilyTestPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

            friends.Should().BeEmpty($"{assembly.GetName().Name} opens its internals to Eca.Tests.* only");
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

    private static bool IsCollectionFamily(string name) =>
        name == CollectionName || name.StartsWith(CollectionFamilyPrefix, StringComparison.Ordinal);

    private static IReadOnlyList<Assembly> FamilyAssemblies() =>
        Directory.EnumerateFiles(AppContext.BaseDirectory, FamilyPrefix + "*.dll")
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
}
