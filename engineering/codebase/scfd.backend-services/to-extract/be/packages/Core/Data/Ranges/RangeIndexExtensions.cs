namespace WoD.Sdk.Beta.Be.Data.Ranges;

/// <summary>Extends the indexed items of a range.</summary>
public static class RangeIndexExtensions
{
    /// <summary>Finds the positions of the items whose key occurs more than once, the first one included.</summary>
    /// <typeparam name="TKey">The key two items are compared by.</typeparam>
    /// <param name="items">Each item's position and key; leave out an item without a key.</param>
    /// <returns>The positions of every occurrence of a repeated key.</returns>
    public static IReadOnlySet<int> RepeatedIndices<TKey>(this IEnumerable<(int Index, TKey Key)> items)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);

        return items.GroupBy(static item => item.Key, static item => item.Index)
            .Where(static indices => indices.Skip(1).Any())
            .SelectMany(static indices => indices)
            .ToHashSet();
    }
}
