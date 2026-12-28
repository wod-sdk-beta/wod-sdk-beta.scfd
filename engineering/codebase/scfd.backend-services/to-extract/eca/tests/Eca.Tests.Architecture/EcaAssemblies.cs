using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPackages;

namespace Eca.Tests.Architecture;

/// <summary>Identifies the ECA contract, domain and test kit by type, so stale build output cannot mislead.</summary>
internal static class EcaAssemblies
{
    internal static IReadOnlyList<Assembly> Contracts { get; } =
    [
        typeof(ContentPublisherSpec).Assembly,
        typeof(ContentSourceReadMethod).Assembly,
    ];

    internal static Assembly TestKit { get; } = typeof(ContentPackageChecks).Assembly;

    internal static IReadOnlyList<Assembly> All { get; } = [.. Contracts, TestKit];
}
