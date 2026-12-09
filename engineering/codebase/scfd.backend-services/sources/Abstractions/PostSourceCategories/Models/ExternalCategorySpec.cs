namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

/// <summary>Represents the declaration specification of one category in a source's external tree.</summary>
public sealed record ExternalCategorySpec : ICategoryNode
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <summary>Gets the source's own identifier of the category.</summary>
    public required string NativeId { get; init; }

    /// <inheritdoc />
    public required IReadOnlyDictionary<string, string> Labels { get; init; }

    /// <summary>Gets the source's relative path to the category's listing page.</summary>
    public required string Route { get; init; }

    /// <summary>Gets whether the source offers the category in its own picker.</summary>
    public required bool IsInPicker { get; init; }

    /// <inheritdoc />
    public string? ParentKey
    {
        get
        {
            return CategoryKey.ParentOf(Key);
        }
    }

    /// <inheritdoc />
    public int Depth
    {
        get
        {
            return CategoryKey.DepthOf(Key);
        }
    }
}
