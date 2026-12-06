using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Points at one category of one source's tree: the source key, the layer and the category key, such as
/// OLX.uz's internal <c>real-estate/apartments</c>.</summary>
/// <remarks>A registry derives its typed refs from this class, such as a generated <c>OlxInternalCategory</c>.
/// Equality reads the source, the layer and the key alone, whatever the runtime type, so a typed ref equals the same
/// ref read from the wire. The wire form is <c>{"source":"olx-uz","layer":"internal","key":"real-estate/apartments"}</c>.</remarks>
public class SourceCategoryRef : IEquatable<SourceCategoryRef>
{
    /// <summary>Initializes a ref.</summary>
    /// <param name="source">The source's key, such as <c>olx-uz</c>.</param>
    /// <param name="layer">The tree the key belongs to.</param>
    /// <param name="key">The category's key in that tree, such as <c>real-estate/apartments</c>.</param>
    /// <exception cref="ArgumentException">The source is blank, or the key does not have the
    /// <see cref="CategoryKey"/> form.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The layer is not a defined value.</exception>
    [JsonConstructor]
    public SourceCategoryRef(string source, CategoryLayer layer, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (!Enum.IsDefined(layer))
            throw new ArgumentOutOfRangeException(nameof(layer), layer, "The category layer is not a defined value.");

        if (!CategoryKey.IsValid(key))
            throw new ArgumentException($"The category key '{key}' is not lowercase English kebab-case segments.", nameof(key));

        Source = source;
        Layer = layer;
        Key = key;
    }

    /// <summary>Gets the source's key, such as <c>olx-uz</c>.</summary>
    [JsonPropertyName("source")]
    public string Source { get; }

    /// <summary>Gets the tree the key belongs to.</summary>
    [JsonPropertyName("layer")]
    public CategoryLayer Layer { get; }

    /// <summary>Gets the category's key in that tree, such as <c>real-estate/apartments</c>.</summary>
    [JsonPropertyName("key")]
    public string Key { get; }

    /// <summary>Checks whether two refs point at the same category.</summary>
    /// <param name="left">The first ref.</param>
    /// <param name="right">The second ref.</param>
    /// <returns>Whether both are null, or both have the same source, layer and key.</returns>
    public static bool operator ==(SourceCategoryRef? left, SourceCategoryRef? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Checks whether two refs point at different categories.</summary>
    /// <param name="left">The first ref.</param>
    /// <param name="right">The second ref.</param>
    /// <returns>Whether exactly one is null, or their source, layer or key differ.</returns>
    public static bool operator !=(SourceCategoryRef? left, SourceCategoryRef? right)
    {
        return !(left == right);
    }

    /// <inheritdoc />
    /// <remarks>Compares the source, the layer and the key, ordinally, whatever either ref's runtime type.</remarks>
    public bool Equals(SourceCategoryRef? other)
    {
        return other is not null
            && Layer == other.Layer
            && string.Equals(Source, other.Source, StringComparison.Ordinal)
            && string.Equals(Key, other.Key, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public sealed override bool Equals(object? obj)
    {
        return Equals(obj as SourceCategoryRef);
    }

    /// <inheritdoc />
    public sealed override int GetHashCode()
    {
        return HashCode.Combine(
            StringComparer.Ordinal.GetHashCode(Source), Layer, StringComparer.Ordinal.GetHashCode(Key));
    }

    /// <summary>Gets the ref as <c>{source}:{layer}:{key}</c>, such as
    /// <c>olx-uz:internal:real-estate/apartments</c>.</summary>
    /// <returns>The ref's text.</returns>
    public override string ToString()
    {
        var layer = Layer == CategoryLayer.External ? "external" : "internal";

        return $"{Source}:{layer}:{Key}";
    }
}
