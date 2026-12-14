using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Eca.Tests.Architecture;

/// <summary>Identifies the ECA contract and domain by type so stale build output cannot affect the rules.</summary>
internal static class EcaAssemblies
{
    internal static IReadOnlyList<Assembly> Contracts { get; } =
    [
        typeof(ContentPublisherSpec).Assembly,
        typeof(ContentSourceReadMethod).Assembly,
    ];
}
