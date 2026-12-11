using WoW.Two.Sdk.Beta.Be.Files.Content;
using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoD.Sdk.Beta.Be.Parties.Brands.Models;

/// <summary>Represents a brand: the public name a person or an organization carries.</summary>
public interface IBrand : IHasKey
{
    /// <summary>Gets the brand's name.</summary>
    string Name { get; }

    /// <summary>Gets the brand's description.</summary>
    string Description { get; }

    /// <summary>Gets the brand's logo.</summary>
    FileContentSpec Logo { get; }

    /// <summary>Gets the key of the person or organization that carries the brand; null when unknown.</summary>
    string? OwnerKey { get; }
}
