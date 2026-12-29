using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Omd.Brands.Models;

/// <summary>Represents a brand: the public name an organization carries.</summary>
public interface IBrand : IHasKey
{
    /// <summary>Gets the brand's name.</summary>
    string Name { get; }

    /// <summary>Gets the brand's description, in every language its package writes.</summary>
    LocalizedText Description { get; }

    /// <summary>Gets the brand's logo.</summary>
    FileContentSpec Logo { get; }

    /// <summary>Gets the key of the organization that carries the brand.</summary>
    OrganizationKey OrganizationKey { get; }
}
