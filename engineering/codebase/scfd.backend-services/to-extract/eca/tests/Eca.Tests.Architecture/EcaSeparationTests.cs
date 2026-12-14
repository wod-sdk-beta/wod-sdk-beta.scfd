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
    private const string ContractName = "WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract";
    private const string AggregatesName = "WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract";
    private const string DomainName = "WoD.Sdk.Beta.Be.Eca.Domain.ToExtract";
    private const string PersistenceName = "WoD.Sdk.Beta.Be.Eca.Persistence.ToExtract";
    private const string RegistrationName = "WoD.Sdk.Beta.Be.Eca.Registration.ToExtract";
    // The be sdk's data packages and EF Core: the persistence alone takes them, with the validator provider and DI.
    private const string SdkName = "WoD.Sdk.Beta.Be";
    private static readonly string[] PersistenceFrameworkNames =
        ["Microsoft.EntityFrameworkCore", "Microsoft.EntityFrameworkCore.Abstractions", "Microsoft.EntityFrameworkCore.Relational",
            "Microsoft.Extensions.DependencyInjection.Abstractions", "FluentValidation"];
    // The Collection family is SCFD's and comes after ECA: the ECA contracts know nothing of it.
    private const string CollectionName = "WoD.Sdk.Beta.Be.Scfd.Collection";
    private const string CollectionFamilyPrefix = "WoD.Sdk.Beta.Be.Scfd.Collection.";
    private const string KernelName = "WoD.Sdk.Beta.Be.Abstractions";
    private const string FilesAbstractionsName = "WoD.Sdk.Beta.Be.Files.Abstractions";
    // The social media family comes after ECA's contract: the contract and the aggregates know nothing of it.
    private const string SocialMediaPrefix = "WoD.Sdk.Beta.Be.Eca.SocialMedia";
    // Platforms (the platform instance type) comes before ECA: the contract and the aggregates take it, it takes nothing of ECA.
    private const string PlatformsAbstractionsName = "WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract";
    private const string DataAbstractionsName = "WoD.Sdk.Beta.Be.Data.Abstractions";
    // OMD (the organization key) comes before ECA: the contract takes it, it takes nothing of ECA.
    private const string OmdAbstractionsName = "WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract";
    // The pieces bound for the core kernel come before ECA: the contract takes them, they take nothing of ECA.
    private const string PendingKernelName = "WoD.Sdk.Beta.Be.Abstractions.ToExtract";
    // SCFD names: packages and adapters (WoD.Sdk.Beta.Be.Scfd*), test tiers (Scfd*.Tests.*) and hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoD.Sdk.Beta.Be.Scfd", "Scfd", "SCFD"];
    // The contracts' own test tier: Eca.Tests.*.
    private static readonly string[] FamilyTestPrefixes = ["Eca.Tests."];
    // The framework, DI, options and ORM namespaces the contract and the aggregates must not use.
    private static readonly string[] FrameworkNamespaces = ["Microsoft", "Npgsql"];

    [Fact]
    public void Family_ShouldIncludeTheAggregatesAndTheContract()
    {
        FamilyAssemblies().Select(assembly => assembly.GetName().Name).Should().Contain([AggregatesName, ContractName, PersistenceName, RegistrationName]);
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
    public void ContractAndAggregates_ShouldReferenceNoSocialMediaAssembly()
    {
        var socialMedia = ContractAndAggregates()
            .SelectMany(assembly => assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? ""))
            .Where(name => name.StartsWith(SocialMediaPrefix, StringComparison.Ordinal));

        socialMedia.Should().BeEmpty("a content source names its platform by Platforms' PlatformInstanceType, so the contract and the aggregates know nothing of the social media family");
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
    public void Aggregates_ShouldReferenceTheContractTheDomainTheKernelItsPendingPiecesTheDataAbstractionsThePlatformsAbstractionsTheOmdAbstractionsAndTheRuntimeAlone() =>
        OtherReferences(AggregatesName, ContractName, DomainName, KernelName, DataAbstractionsName, PlatformsAbstractionsName, OmdAbstractionsName, PendingKernelName)
            .Should().BeEmpty("the ECA aggregates take no framework reference, third-party package, DI or ORM");

    [Fact]
    public void Persistence_ShouldReferenceTheEcaPackagesTheirFoundationsTheSdkDataPackagesAndEfCoreAlone() =>
        OtherReferences(PersistenceName, [AggregatesName, ContractName, DomainName, KernelName, DataAbstractionsName, PlatformsAbstractionsName,
                OmdAbstractionsName, PendingKernelName, SdkName, .. PersistenceFrameworkNames])
            .Should().BeEmpty("the ECA persistence takes the aggregates, the be sdk's data packages and EF Core, and nothing of SCFD");

    [Fact]
    public void Persistence_ShouldReferenceNoSocialMediaAssembly() =>
        FamilyAssemblies().Single(assembly => assembly.GetName().Name == PersistenceName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => name.StartsWith(SocialMediaPrefix, StringComparison.Ordinal))
            .Should().BeEmpty("the ECA persistence maps the aggregates alone");

    [Fact]
    public void Registration_ShouldReferenceTheEcaPackagesTheirFoundationsTheSdkDataPackagesAndDiAlone() =>
        OtherReferences(RegistrationName, [AggregatesName, ContractName, DomainName, KernelName, DataAbstractionsName, PlatformsAbstractionsName,
                OmdAbstractionsName, PendingKernelName, SdkName, FilesAbstractionsName, "Microsoft.Extensions.DependencyInjection.Abstractions"])
            .Should().BeEmpty("the ECA registration takes the ECA packages, the be sdk's data packages and DI, and nothing of SCFD");

    [Fact]
    public void Registration_ShouldReferenceNoSocialMediaAssembly() =>
        FamilyAssemblies().Single(assembly => assembly.GetName().Name == RegistrationName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => name.StartsWith(SocialMediaPrefix, StringComparison.Ordinal))
            .Should().BeEmpty("the ECA registration syncs the aggregates alone");

    [Fact]
    public void Contract_ShouldReferenceOnlyTheDomainTheKernelItsPendingPiecesTheFilesAbstractionsThePlatformsAbstractionsTheOmdAbstractionsAndTheRuntime() =>
        OtherReferences(ContractName, DomainName, KernelName, PendingKernelName, FilesAbstractionsName, PlatformsAbstractionsName, OmdAbstractionsName)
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
