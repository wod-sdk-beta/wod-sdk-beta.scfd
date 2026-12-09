using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;

/// <summary>Represents the declaration specification of a post source.</summary>
public sealed record PostSourceSpec : IHasKey
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <summary>Gets the key of the publisher that runs the source.</summary>
    public required string PostPublisherKey { get; init; }

    /// <summary>Gets the source's name; every source has one.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the source's type: the platform it publishes on.</summary>
    public required PostSourceType Type { get; init; }

    /// <summary>Gets the address the source is read from.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the way the source is read.</summary>
    public required PostSourceReadMethod ReadMethod { get; init; }
}
