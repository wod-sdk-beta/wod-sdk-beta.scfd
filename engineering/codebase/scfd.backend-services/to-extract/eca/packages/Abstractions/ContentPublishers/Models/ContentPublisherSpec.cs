using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

/// <summary>Represents the declaration specification of a content publisher.</summary>
/// <remarks>A publisher shares its organization's key, one to one.</remarks>
public sealed record ContentPublisherSpec : IHasKey<OrganizationKey>
{
    /// <inheritdoc />
    public required OrganizationKey Key { get; init; }

    /// <summary>Gets the publisher's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the publisher's description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the publisher's logo.</summary>
    public required FileContentSpec Logo { get; init; }
}
