using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

namespace Scfd.Collection.Tests.Architecture;

/// <summary>Enforces the Collection dependency rules of <c>engineering/development/sources-family.md</c>.</summary>
public sealed class CollectionDependencyTests
{
    // The ECA packages (to-extract/eca), the family before Collection.
    private const string FamilyPrefix = "WoD.Sdk.Beta.Be.Eca.";
    private const string OlxName = "WoD.Sdk.Beta.Be.Scfd.Sources.Olx";
    private const string CollectionName = "WoD.Sdk.Beta.Be.Scfd.Collection";
    private const string CollectionFamilyPrefix = "WoD.Sdk.Beta.Be.Scfd.Collection.";
    private const string CollectionTestsPrefix = "Scfd.Collection.Tests.";
    private const string EcaContractName = "WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract";
    private const string KernelAbstractionsName = "WoD.Sdk.Beta.Be.Abstractions";
    // The kernel's staged types (to-extract/be); a kept sentence is one of them.
    private const string StagedKernelName = "WoD.Sdk.Beta.Be.Abstractions.ToExtract";
    private const string CorePrefix = "WoD.Sdk.Beta.Be.";
    private const string KernelName = "WoD.Sdk.Beta.Be";

    // The SCFD engine: its packages (WoD.Sdk.Beta.Be.Scfd.*, ScfdAdapters.*) and its hosts (Scfd.*, SCFD.*).
    private static readonly string[] EnginePrefixes = ["WoD.Sdk.Beta.Be.Scfd", "Scfd", "SCFD"];

    private static readonly string[] RuntimePrefixes = ["System", "netstandard", "mscorlib"];

    // The runtime and the ASP.NET shared framework (Microsoft.OpenApi ships inside it).
    private static readonly string[] FrameworkPrefixes =
        ["System", "netstandard", "mscorlib", "Microsoft.AspNetCore", "Microsoft.Extensions", "Microsoft.Net.Http", "Microsoft.OpenApi"];

    [Fact]
    public void Collection_ShouldReferenceOnlyTheSourcesFamilyTheKernelCoreAndTheAspNetFramework()
    {
        var references = typeof(SourceCollectionBroker).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => !IsAllowed(name))
            .ToList();

        references.Should().BeEmpty(
            "Scfd.Collection takes the ECA packages, Scfd.Collection.*, the kernel, core and the ASP.NET framework, never an SCFD engine package");
    }

    [Fact]
    public void CollectionContract_ShouldReferenceOnlyTheSourcesContractTheKernelAndTheRuntime()
    {
        var references = typeof(ISourceCollectionBroker).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => name is not (EcaContractName or KernelAbstractionsName or StagedKernelName))
            .Where(name => !RuntimePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToList();

        references.Should().BeEmpty(
            "Scfd.Collection.Abstractions takes Eca.Abstractions and the kernel, no framework reference, third-party package or SCFD engine package");
    }

    [Fact]
    public void Family_ShouldIncludeTheCollectionFamilyAndTheOlxSource()
    {
        var names = OwnAssemblies().Select(assembly => assembly.GetName().Name).ToList();

        names.Should().Contain([OlxName, CollectionName, CollectionName + ".Abstractions", CollectionName + ".Testing"]);
    }

    [Fact]
    public void CollectionFamilyAndOlx_ShouldReferenceNoScfdEngineAssembly()
    {
        foreach (var assembly in OwnAssemblies().Append(typeof(CollectionDependencyTests).Assembly))
        {
            var engine = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? "")
                .Where(name => EnginePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
                .Where(name => !IsOwn(name));

            engine.Should().BeEmpty($"{assembly.GetName().Name} belongs to the Collection family or the OLX source, which take no SCFD engine assembly");
        }
    }

    [Fact]
    public void CollectionFamilyAndOlx_ShouldOpenInternalsToTheCollectionTestsOnly()
    {
        foreach (var assembly in OwnAssemblies())
        {
            var friends = assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
                .Select(attribute => attribute.AssemblyName)
                .Where(name => !name.StartsWith(CollectionTestsPrefix, StringComparison.Ordinal));

            friends.Should().BeEmpty($"{assembly.GetName().Name} opens its internals to Scfd.Collection.Tests.* only");
        }
    }

    private static bool IsAllowed(string name)
    {
        return FrameworkPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
            || name.StartsWith(FamilyPrefix, StringComparison.Ordinal)
            || name.StartsWith(CollectionFamilyPrefix, StringComparison.Ordinal)
            || name == KernelName
            || (name.StartsWith(CorePrefix, StringComparison.Ordinal)
                && !EnginePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
    }

    private static bool IsOwn(string name)
    {
        return name == OlxName
            || name == CollectionName
            || name.StartsWith(CollectionFamilyPrefix, StringComparison.Ordinal);
    }

    /// <summary>The Collection family's assemblies and the OLX source, read from the test output.</summary>
    private static IReadOnlyList<Assembly> OwnAssemblies()
    {
        return Directory.EnumerateFiles(AppContext.BaseDirectory, CollectionName + "*.dll")
            .Concat(Directory.EnumerateFiles(AppContext.BaseDirectory, OlxName + ".dll"))
            .Select(path => Assembly.Load(AssemblyName.GetAssemblyName(path)))
            .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
            .ToList();
    }
}
