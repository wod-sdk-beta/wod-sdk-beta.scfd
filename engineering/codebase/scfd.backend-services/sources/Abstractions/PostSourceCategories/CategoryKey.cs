namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Reads a category key's parent, depth and ancestry; the key is the English path every category tree keys its
/// nodes by.</summary>
/// <remarks>A key is lowercase English kebab-case segments separated by <c>/</c>, such as
/// <c>real-estate/apartments</c>; its form and depth limit are in
/// <see cref="Constants.CategoryConstants"/>. A node's parent is its key without the last segment, and its depth is the
/// number of segments, so no node can name a parent its key does not start with. The helpers expect keys a validator
/// passed.</remarks>
public static class CategoryKey
{
    /// <summary>Reads a key's parent: the key without its last segment.</summary>
    /// <param name="key">The key, such as <c>real-estate/apartments</c>.</param>
    /// <returns>The parent's key, such as <c>real-estate</c>; null for a top category.</returns>
    public static string? ParentOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        var separator = key.LastIndexOf('/');

        return separator < 0 ? null : key[..separator];
    }

    /// <summary>Reads a key's level in its tree: the number of its segments, 1 for a top category.</summary>
    /// <param name="key">The key, such as <c>real-estate/apartments</c>.</param>
    /// <returns>The depth, such as 2.</returns>
    public static int DepthOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return key.Count(character => character == '/') + 1;
    }

    /// <summary>Checks whether a key is another key or sits anywhere under it.</summary>
    /// <param name="key">The key to place, such as <c>real-estate/apartments/sale</c>.</param>
    /// <param name="ancestor">The key it may sit under, such as <c>real-estate/apartments</c>.</param>
    /// <returns>Whether <paramref name="key"/> equals <paramref name="ancestor"/> or starts with it and a
    /// <c>/</c>.</returns>
    public static bool IsAtOrUnder(string key, string ancestor)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(ancestor);

        return key.Length == ancestor.Length
            ? string.Equals(key, ancestor, StringComparison.Ordinal)
            : key.Length > ancestor.Length && key[ancestor.Length] == '/'
                && key.StartsWith(ancestor, StringComparison.Ordinal);
    }

    /// <summary>Finds the nearest key at or above a key that a predicate accepts.</summary>
    /// <param name="key">The key to start from, such as <c>real-estate/apartments/sale</c>.</param>
    /// <param name="accepts">The check each key on the way up is put to, the key itself first.</param>
    /// <returns>The nearest accepted key; null when neither the key nor an ancestor is accepted.</returns>
    public static string? NearestAtOrAbove(string key, Func<string, bool> accepts)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(accepts);

        for (string? current = key; current is not null; current = ParentOf(current))
        {
            if (accepts(current))
                return current;
        }

        return null;
    }
}
