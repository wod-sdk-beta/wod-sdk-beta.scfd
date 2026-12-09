using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Points at one category of one source: the source key, the layer and the category key, such as OLX.uz's
/// internal <c>RealEstateApartments</c>.</summary>
/// <remarks>The key is the name of the member of the registry's category enum for the layer. A registry makes its refs from
/// its enums, such as <c>OlxInternalCategoryType.RealEstateApartments.ToRef()</c>. Equality reads the source, the layer and the
/// key alone, whatever the runtime type, so a ref equals the same ref read from the wire. The wire form is
/// <c>{"source":"olx_uz_website","layerType":"internal","key":"RealEstateApartments"}</c>.</remarks>
public class PostSourceCategoryRef : IEquatable<PostSourceCategoryRef>
{
    /// <summary>Initializes a ref.</summary>
    /// <param name="source">The post source's key, such as <c>olx_uz_website</c>.</param>
    /// <param name="layerType">The category enum the key belongs to.</param>
    /// <param name="key">The name of the category's enum member, such as <c>RealEstateApartments</c>.</param>
    /// <remarks>The constructor checks no data: a ref read from the wire is valid only after its validator passed it.</remarks>
    [JsonConstructor]
    public PostSourceCategoryRef(string source, CategoryLayerType layerType, string key)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(key);

        Source = source;
        LayerType = layerType;
        Key = key;
    }

    /// <summary>Gets the post source's key.</summary>
    [JsonPropertyName("source")]
    public string Source { get; }

    /// <summary>Gets the category enum the key belongs to.</summary>
    [JsonPropertyName("layerType")]
    public CategoryLayerType LayerType { get; }

    /// <summary>Gets the name of the category's enum member.</summary>
    [JsonPropertyName("key")]
    public string Key { get; }

    /// <summary>Checks whether two refs point at the same category.</summary>
    /// <param name="left">The first ref.</param>
    /// <param name="right">The second ref.</param>
    /// <returns>Whether both are null, or both have the same source, layer and key.</returns>
    public static bool operator ==(PostSourceCategoryRef? left, PostSourceCategoryRef? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Checks whether two refs point at different categories.</summary>
    /// <param name="left">The first ref.</param>
    /// <param name="right">The second ref.</param>
    /// <returns>Whether exactly one is null, or their source, layer or key differ.</returns>
    public static bool operator !=(PostSourceCategoryRef? left, PostSourceCategoryRef? right)
    {
        return !(left == right);
    }

    /// <inheritdoc />
    /// <remarks>Compares the source, the layer and the key, ordinally, whatever either ref's runtime type.</remarks>
    public bool Equals(PostSourceCategoryRef? other)
    {
        return other is not null
            && LayerType == other.LayerType
            && string.Equals(Source, other.Source, StringComparison.Ordinal)
            && string.Equals(Key, other.Key, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public sealed override bool Equals(object? obj)
    {
        return Equals(obj as PostSourceCategoryRef);
    }

    /// <inheritdoc />
    public sealed override int GetHashCode()
    {
        return HashCode.Combine(
            StringComparer.Ordinal.GetHashCode(Source), LayerType, StringComparer.Ordinal.GetHashCode(Key));
    }

    /// <summary>Gets the ref as <c>{source}:{layer}:{key}</c>, such as
    /// <c>olx_uz_website:internal:RealEstateApartments</c>.</summary>
    /// <returns>The ref's text.</returns>
    public override string ToString()
    {
        var layer = LayerType == CategoryLayerType.External ? "external" : "internal";

        return $"{Source}:{layer}:{Key}";
    }
}
