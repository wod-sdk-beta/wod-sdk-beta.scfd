using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Represents a catalog read: exactly one of <see cref="Category"/> or <see cref="Url"/>.</summary>
/// <remarks>A registry's request derives from this one and adds only the registry's filters (<c>OlxGetAllRequest</c>).</remarks>
public record SourceGetAllRequest
{
    /// <summary>Gets the registry's external or internal category; a category of another registry fails validation.</summary>
    public SourceCategoryRef? Category { get; init; }

    /// <summary>Gets a saved catalog or filter URL on the registry's host.</summary>
    public Uri? Url { get; init; }

    /// <summary>Gets the deals to read, such as rent; empty reads every deal the category has.</summary>
    public IReadOnlyList<SourceDeal> Deals { get; init; } = [];

    /// <summary>Gets the registry's region slug, such as <c>tashkent</c>.</summary>
    public string? Region { get; init; }

    /// <summary>Gets the free-text query.</summary>
    public string? Query { get; init; }

    /// <summary>Gets the previous page's <see cref="SourceCollectionPage.Next"/>; it walks the routes, then the pages.</summary>
    public string? Cursor { get; init; }
}
