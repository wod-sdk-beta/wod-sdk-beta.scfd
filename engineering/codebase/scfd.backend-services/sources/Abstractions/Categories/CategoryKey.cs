using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Holds the form of a category key, the English path every category tree keys its nodes by, and reads a
/// key's parent and depth from it.</summary>
/// <remarks>A key is lowercase English kebab-case segments separated by <c>/</c>, such as
/// <c>real-estate/apartments</c>. A node's parent is its key without the last segment, and its depth is the number of
/// segments, so no node can name a parent its key does not start with.</remarks>
public static partial class CategoryKey
{
    /// <summary>Holds the maximum allowed category key depth in path segments.</summary>
    public const int MaxDepth = 6;

    /// <summary>Checks whether a key has the key form: segments of <c>[a-z0-9]+(-[a-z0-9]+)*</c> separated by
    /// <c>/</c>.</summary>
    /// <param name="key">The key to check.</param>
    /// <returns>Whether the key has the form; false for null.</returns>
    public static bool IsValid(string? key)
    {
        return key is not null && Form().IsMatch(key);
    }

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

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Form();
}
