using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Omd.Brands.Models;

/// <summary>Represents the declaration specification of a brand.</summary>
public sealed record BrandSpec : IBrand
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <inheritdoc />
    public required string Name { get; init; }

    /// <inheritdoc />
    public required LocalizedText Description { get; init; }

    /// <inheritdoc />
    public required FileContentSpec Logo { get; init; }

    /// <inheritdoc />
    public required OrganizationKey OrganizationKey { get; init; }
}
