using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;

/// <summary>Represents what a source package declares: organizations, brands, publishers, sources, bindings.</summary>
/// <remarks>A package registers one; a consumer resolves every registered declaration as a set.</remarks>
public sealed record ContentPackageDeclaration
{
    /// <summary>Gets the organizations the package declares.</summary>
    public required IReadOnlyList<OrganizationSpec> Organizations { get; init; }

    /// <summary>Gets the brands the package declares.</summary>
    public required IReadOnlyList<BrandSpec> Brands { get; init; }

    /// <summary>Gets the content publishers the package declares.</summary>
    public required IReadOnlyList<ContentPublisherSpec> ContentPublishers { get; init; }

    /// <summary>Gets the content sources the package declares.</summary>
    public required IReadOnlyList<ContentSourceSpec> ContentSources { get; init; }

    /// <summary>Gets the external category enum each declared source binds; none by default.</summary>
    public IReadOnlyList<ContentSourceCategoryBinding> CategoryBindings { get; init; } = [];
}
