using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

namespace Scfd.Collection.Tests.Architecture;

/// <summary>
/// The Collection family's dependency rule (engineering/development/sources-family.md): the Collection assembly
/// references the Scfd.Sources.* family, the kernel and core, the ASP.NET framework and the runtime, and nothing else.
/// It is a reflection rule because it reads assembly references, which a type-level NetArchTest rule cannot see.
/// </summary>
public sealed class CollectionDependencyTests
{
    private const string FamilyPrefix = "WoW.Two.Sdk.Beta.Be.Scfd.Sources.";
    private const string CorePrefix = "WoW.Two.Sdk.Beta.Be.";
    private const string KernelName = "WoW.Two.Sdk.Beta.Be";

    // The SCFD engine: its packages (WoW.Two.Sdk.Beta.Be.Scfd.*, ScfdAdapters.*) and its hosts (Scfd.*, SCFD.*).
    private static readonly string[] EnginePrefixes = ["WoW.Two.Sdk.Beta.Be.Scfd", "Scfd", "SCFD"];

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
            "Scfd.Collection takes Scfd.Sources.*, the kernel, core and the ASP.NET framework, never an SCFD engine package");
    }

    private static bool IsAllowed(string name) =>
        FrameworkPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
        || name.StartsWith(FamilyPrefix, StringComparison.Ordinal)
        || name == KernelName
        || (name.StartsWith(CorePrefix, StringComparison.Ordinal)
            && !EnginePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
}
