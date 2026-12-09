using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Maps an internal test category to the external test categories a dictionary lists for it.</summary>
/// <typeparam name="TInternal">The internal category enum.</typeparam>
/// <typeparam name="TExternal">The external category enum.</typeparam>
/// <param name="map">The external categories each internal category merges; an absent category maps none.</param>
public sealed class DictionaryCategoryMapper<TInternal, TExternal>(IReadOnlyDictionary<TInternal, TExternal[]> map)
    : IPostSourceCategoryMapper<TInternal, TExternal>
    where TInternal : struct, Enum
    where TExternal : struct, Enum
{
    /// <inheritdoc />
    public IReadOnlyList<TExternal> Map(TInternal category)
    {
        return map.TryGetValue(category, out var merged) ? merged : [];
    }
}
