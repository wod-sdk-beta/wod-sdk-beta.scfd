using WoW.Two.Sdk.Beta.Be.Files.Content;

namespace WoD.Sdk.Beta.Be.Parties.Brands.Models;

/// <summary>Represents a brand: the public name a person or an organization carries.</summary>
public interface IBrand
{
    /// <summary>Gets the brand's name.</summary>
    string Name { get; }

    /// <summary>Gets the brand's description.</summary>
    string Description { get; }

    /// <summary>Gets the brand's logo.</summary>
    FileContentSpec Logo { get; }
}
