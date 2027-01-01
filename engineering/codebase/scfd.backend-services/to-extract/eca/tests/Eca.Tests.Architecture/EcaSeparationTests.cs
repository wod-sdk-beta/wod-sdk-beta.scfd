using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using NetArchTest.Rules;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace Eca.Tests.Architecture;

/// <summary>Enforces the layer rules of ECA's contracts and test kit: they take what lies beneath them alone.</summary>
public sealed class EcaSeparationTests
{
    private const string FamilyPrefix = "WoD.Sdk.Beta.Be.Eca.";
    private const string ContractName = "WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract";
    private const string DomainName = "WoD.Sdk.Beta.Be.Eca.Domain.ToExtract";
    // The Collection family is SCFD's and comes after ECA: the ECA contracts know nothing of it.
    private const string CollectionName = "WoD.Sdk.Beta.Be.Scfd.Collection";
    private const string CollectionFamilyPrefix = "WoD.Sdk.Beta.Be.Scfd.Collection.";
    private const string KernelName = "WoD.Sdk.Beta.Be.Abstractions";
    private const string FilesAbstractionsName = "WoD.Sdk.Beta.Be.Files.Abstractions";
    private const string SocialMediaPrefix = "WoD.Sdk.Beta.Be.Eca.SocialMedia";
    private const string TestKitName = "WoD.Sdk.Beta.Be.Eca.Testing.ToExtract";
    // The test kits beneath ECA's: the pending core one, ORE's URL checks and OMD's organization and brand checks.
    private const string PendingTestKitName = "WoD.Sdk.Beta.Be.Testing.ToExtract";
    private const string OreTestKitName = "WoD.Sdk.Beta.Be.Ore.Testing.ToExtract";
    private const string OmdTestKitName = "WoD.Sdk.Beta.Be.Omd.Testing.ToExtract";
    // The core test kit package brings Verify, whose build stamps an attribute on every assembly that reaches it.
    private const string VerifyName = "Verify.Xunit";
    // Platforms (the platform instance type) comes before ECA: the contract references it.
    private const string PlatformsAbstractionsName = "WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract";
    // OMD (the organization key) comes before ECA: the contract takes it, it takes nothing of ECA.
    private const string OmdAbstractionsName = "WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract";
    // The pieces bound for the core kernel come before ECA: the contract takes them, they take nothing of ECA.
    private const string PendingKernelName = "WoD.Sdk.Beta.Be.Abstractions.ToExtract";
    // SCFD names: packages and adapters (WoD.Sdk.Beta.Be.Scfd*), test tiers (Scfd*.Tests.*) and hosts (SCFD.*).
    private static readonly string[] ScfdPrefixes = ["WoD.Sdk.Beta.Be.Scfd", "Scfd", "SCFD"];
    // The contracts' own test tier: Eca.Tests.*.
    private static readonly string[] FamilyTestPrefixes = ["Eca.Tests."];
    private static readonly string[] FrameworkNamespaces = ["Microsoft", "Npgsql"];
    private static readonly string[] StorageNamespaces = ["Entities", "Repositories", "Persistence", "Store"];
    private static readonly string[] StorageSuffixes = ["Entity", "Repository", "DbContext", "Store", "SyncService"];

    [Fact]
    public void Declarations_ShouldStayInTheContractAndTheReadMethodInTheDomain()
    {
        typeof(ContentPublisherSpec).Assembly.GetName().Name.Should().Be(ContractName);
        typeof(ContentSourceSpec).Assembly.GetName().Name.Should().Be(ContractName);
        typeof(ContentSourceKey).Assembly.GetName().Name.Should().Be(ContractName);
        typeof(ContentSourceCategoryBinding).Assembly.GetName().Name.Should().Be(ContractName);
        typeof(ContentPackageDeclaration).Assembly.GetName().Name.Should().Be(ContractName);
        typeof(ContentSourceReadMethod).Assembly.GetName().Name.Should().Be(DomainName);
    }

    [Fact]
    public void Family_ShouldDeclareNoEntitiesRepositoriesOrStore()
    {
        var storage = EcaAssemblies.All
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type =>
            {
                var name = type.Name.Split('`')[0];
                return (type.Namespace ?? "").Split('.').Any(part => StorageNamespaces.Contains(part))
                    || StorageSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));
            })
            .Select(type => type.FullName ?? type.Name);

        storage.Should().BeEmpty("ECA declares content packages and leaves their storage and sync to the host");
    }

    [Fact]
    public void FamilyAssemblies_ShouldReferenceNoScfdAssembly()
    {
        foreach (var assembly in EcaAssemblies.All.Append(typeof(EcaSeparationTests).Assembly))
        {
            var scfd = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? "")
                .Where(name => ScfdPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

            scfd.Should().BeEmpty($"{assembly.GetName().Name} belongs to the registry-neutral ECA, bound for its own repository");
        }
    }

    [Fact]
    public void Contract_ShouldReferenceNoCollectionAssembly()
    {
        var collection = EcaAssemblies.Contracts.Single(assembly => assembly.GetName().Name == ContractName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(IsCollectionFamily);

        collection.Should().BeEmpty("ECA comes before Scfd.Collection, so its contract knows nothing of collection");
    }

    [Fact]
    public void Family_ShouldReferenceNoSocialMediaAssembly()
    {
        var socialMedia = EcaAssemblies.All
            .SelectMany(assembly => assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? ""))
            .Where(name => name.StartsWith(SocialMediaPrefix, StringComparison.Ordinal));

        socialMedia.Should().BeEmpty("a content source names its platform by Platforms' PlatformInstanceType");
    }

    [Fact]
    public void Contract_ShouldNotUseAnyCollectionType()
    {
        var result = Types.InAssembly(EcaAssemblies.Contracts.Single(assembly => assembly.GetName().Name == ContractName))
            .ShouldNot().HaveDependencyOn(CollectionName)
            .GetResult();

        Failing(result).Should().BeEmpty("the ECA contract holds no collection seam: publishers, sources and categories only");
    }

    [Fact]
    public void Domain_ShouldReferenceOnlyTheRuntime()
    {
        OtherReferences(DomainName).Should().BeEmpty("the read method is independent of the contract and the SDK");
    }

    [Fact]
    public void Contract_ShouldReferenceOnlyTheDomainAndItsFoundationalContracts()
    {
        OtherReferences(ContractName, DomainName, KernelName, PendingKernelName, FilesAbstractionsName, PlatformsAbstractionsName, OmdAbstractionsName)
            .Should().BeEmpty("the ECA contract takes no store, framework reference, third-party package, DI or options");
    }

    [Fact]
    public void TestKit_ShouldReferenceOnlyTheContractsAndTheTestKitsBeneathIt()
    {
        OtherReferences(TestKitName, ContractName, DomainName, KernelName, PendingKernelName, FilesAbstractionsName,
                PlatformsAbstractionsName, OmdAbstractionsName, PendingTestKitName, OreTestKitName, OmdTestKitName, VerifyName)
            .Should().BeEmpty("the ECA test kit takes the contracts it checks and the test kits it builds on");
    }

    [Fact]
    public void TestKit_ShouldKeepEveryPublicTypeUnderItsNamespace()
    {
        var result = Types.InAssembly(EcaAssemblies.TestKit)
            .That().ArePublic()
            .Should().ResideInNamespaceStartingWith(FamilyPrefix + "Testing")
            .GetResult();

        Failing(result).Should().BeEmpty();
    }

    [Fact]
    public void ContractAndDomain_ShouldKeepEveryPublicTypeUnderTheEcaNamespace()
    {
        var result = Types.InAssemblies(EcaAssemblies.Contracts)
            .That().ArePublic()
            .Should().ResideInNamespaceStartingWith(FamilyPrefix.TrimEnd('.'))
            .GetResult();

        Failing(result).Should().BeEmpty();
    }

    [Fact]
    public void Family_ShouldNotUseFrameworkDiOptionsOrOrmTypes()
    {
        var result = Types.InAssemblies(EcaAssemblies.All)
            .ShouldNot().HaveDependencyOnAny(FrameworkNamespaces)
            .GetResult();

        Failing(result).Should().BeEmpty("the ECA domain, contract and test kit take no framework, DI, options or ORM type");
    }

    [Fact]
    public void FamilyAssemblies_ShouldOpenInternalsToTheFamilyTestsOnly()
    {
        foreach (var assembly in EcaAssemblies.All)
        {
            var friends = assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
                .Select(attribute => attribute.AssemblyName)
                .Where(name => !FamilyTestPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

            friends.Should().BeEmpty($"{assembly.GetName().Name} opens its internals to Eca.Tests.* only");
        }
    }

    /// <summary>Lists every type a rule rejected, so one failure shows the whole set.</summary>
    private static IReadOnlyList<string> Failing(TestResult result)
    {
        return result.FailingTypeNames?.ToList() ?? [];
    }

    /// <summary>Reads what a family assembly references beyond the allowed names and the runtime.</summary>
    private static IReadOnlyList<string> OtherReferences(string assemblyName, params string[] allowed)
    {
        return EcaAssemblies.All.Single(assembly => assembly.GetName().Name == assemblyName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => !allowed.Contains(name) && name != "netstandard" && name != "mscorlib"
                && !name.StartsWith("System", StringComparison.Ordinal))
            .ToList();
    }

    private static bool IsCollectionFamily(string name)
    {
        return name == CollectionName || name.StartsWith(CollectionFamilyPrefix, StringComparison.Ordinal);
    }
}
