using WoW.Two.Sdk.Beta.Be.Files.Content;
using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

/// <summary>Represents the declaration specification of a post publisher.</summary>
public sealed record PostPublisherSpec : IHasKey
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the publisher's description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the publisher's logo.</summary>
    public required FileContentSpec Logo { get; init; }
}
