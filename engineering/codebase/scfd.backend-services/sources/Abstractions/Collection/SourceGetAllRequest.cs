using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Represents a source catalog read request.</summary>
public record SourceGetAllRequest
{
    /// <summary>Gets the registry's external or internal category.</summary>
    public PostSourceCategoryRef? Category { get; init; }

    /// <summary>Gets the URL of a catalog view.</summary>
    public Uri? Url { get; init; }

    /// <summary>Gets the deals to read, such as rent.</summary>
    public IReadOnlyList<CategoryDealType> Deals { get; init; } = [];

    /// <summary>Gets the region filter.</summary>
    public string? Region { get; init; }

    /// <summary>Gets the free-text query.</summary>
    public string? Query { get; init; }

    /// <summary>Gets the cursor for the next catalog page.</summary>
    public string? Cursor { get; init; }
}
