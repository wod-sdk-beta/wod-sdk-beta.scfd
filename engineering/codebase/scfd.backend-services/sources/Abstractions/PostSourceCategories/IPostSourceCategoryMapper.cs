namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Defines the map from a registry's internal categories to the external categories each merges.</summary>
/// <typeparam name="TInternal">The registry's internal category enum.</typeparam>
/// <typeparam name="TExternal">The registry's external category enum.</typeparam>
public interface IPostSourceCategoryMapper<TInternal, TExternal>
    where TInternal : struct, Enum
    where TExternal : struct, Enum
{
    /// <summary>Maps an internal category to the external categories it merges; a parent maps none, since it gets its
    /// children's.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The external categories the category merges, each covering its whole route subtree; none for a
    /// parent.</returns>
    IReadOnlyList<TExternal> Map(TInternal category);
}
