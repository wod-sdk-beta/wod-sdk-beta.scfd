using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

namespace Scfd.Collection.Tests.Architecture;

/// <summary>Enforces the Collection dependency rule of <c>engineering/development/sources-family.md</c>.</summary>
public sealed class CollectionDependencyTests
{
    private const string FamilyPrefix = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.";
    private const string CollectionFamilyPrefix = "WoW.Two.Sdk.Beta.Be.Scfd.Collection.";
    private const string SourcesContractName = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.Abstractions";
    private const string KernelAbstractionsName = "WoW.Two.Sdk.Beta.Be.Abstractions";
    private const string CorePrefix = "WoW.Two.Sdk.Beta.Be.";
    private const string KernelName = "WoW.Two.Sdk.Beta.Be";

    // The SCFD engine: its packages (WoW.Two.Sdk.Beta.Be.Scfd.*, ScfdAdapters.*) and its hosts (Scfd.*, SCFD.*).
    private static readonly string[] EnginePrefixes = ["WoW.Two.Sdk.Beta.Be.Scfd", "Scfd", "SCFD"];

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
            "Scfd.Collection takes Scfd.Sources.*, Scfd.Collection.*, the kernel, core and the ASP.NET framework, never an SCFD engine package");
    }

    [Fact]
    public void CollectionContract_ShouldReferenceOnlyTheSourcesContractTheKernelAndTheRuntime()
    {
        var references = typeof(ISourceCollectionBroker).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .Where(name => name != SourcesContractName && name != KernelAbstractionsName)
            .Where(name => !RuntimePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToList();

        references.Should().BeEmpty(
            "Scfd.Collection.Abstractions takes Scfd.Sources.Abstractions and the kernel, no framework reference, third-party package or SCFD engine package");
    }

    private static bool IsAllowed(string name) =>
        FrameworkPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
        || name.StartsWith(FamilyPrefix, StringComparison.Ordinal)
        || name.StartsWith(CollectionFamilyPrefix, StringComparison.Ordinal)
        || name == KernelName
        || (name.StartsWith(CorePrefix, StringComparison.Ordinal)
            && !EnginePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
}
