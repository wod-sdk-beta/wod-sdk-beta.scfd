namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

/// <summary>Represents the declaration specification of a post source's own category tree, the external layer.</summary>
/// <remarks>Only a spec its validator passed may load a <see cref="ExternalCategoryTree"/>.</remarks>
public sealed record ExternalCategoryTreeSpec
{
    /// <summary>Gets the key of the post source the tree belongs to, such as <c>olx_uz_website</c>; every category ref
    /// into the tree names it.</summary>
    public required string PostSourceKey { get; init; }

    /// <summary>Gets the source's own categories, in any order; a parent may follow its children.</summary>
    public required IReadOnlyList<ExternalCategorySpec> Categories { get; init; }
}
