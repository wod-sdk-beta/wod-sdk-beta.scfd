using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

/// <summary>Points at one category of one source: the source key, the layer and the category key.</summary>
/// <remarks>Described in <c>engineering/development/source-categories.md</c>.</remarks>
public class PostSourceCategoryRefModel : IEquatable<PostSourceCategoryRefModel>
{
    /// <summary>Initializes a ref.</summary>
    /// <param name="source">The post source's key, such as <c>olx_uz_website</c>.</param>
    /// <param name="layerType">The category enum the key belongs to.</param>
    /// <param name="key">The name of the category's enum member, such as <c>RealEstateApartments</c>.</param>
    /// <remarks>Checks no data; a ref read from the wire is valid only after its validator passed it.</remarks>
    [JsonConstructor]
    public PostSourceCategoryRefModel(string source, PostSourceCategoryLayerType layerType, string key)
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
    public PostSourceCategoryLayerType LayerType { get; }

    /// <summary>Gets the name of the category's enum member.</summary>
    [JsonPropertyName("key")]
    public string Key { get; }

    /// <summary>Checks whether two refs point at the same category.</summary>
    /// <param name="left">The first ref.</param>
    /// <param name="right">The second ref.</param>
    /// <returns>Whether both are null, or both have the same source, layer and key.</returns>
    public static bool operator ==(PostSourceCategoryRefModel? left, PostSourceCategoryRefModel? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Checks whether two refs point at different categories.</summary>
    /// <param name="left">The first ref.</param>
    /// <param name="right">The second ref.</param>
    /// <returns>Whether exactly one is null, or their source, layer or key differ.</returns>
    public static bool operator !=(PostSourceCategoryRefModel? left, PostSourceCategoryRefModel? right)
    {
        return !(left == right);
    }

    /// <inheritdoc />
    /// <remarks>Compares the source, the layer and the key, ordinally.</remarks>
    public bool Equals(PostSourceCategoryRefModel? other)
    {
        return other is not null
            && LayerType == other.LayerType
            && string.Equals(Source, other.Source, StringComparison.Ordinal)
            && string.Equals(Key, other.Key, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public sealed override bool Equals(object? obj)
    {
        return Equals(obj as PostSourceCategoryRefModel);
    }

    /// <inheritdoc />
    public sealed override int GetHashCode()
    {
        return HashCode.Combine(
            StringComparer.Ordinal.GetHashCode(Source), LayerType, StringComparer.Ordinal.GetHashCode(Key));
    }

    /// <summary>Gets the ref as <c>{source}:{layer}:{key}</c>.</summary>
    /// <returns>The ref's text.</returns>
    public override string ToString()
    {
        var layer = LayerType == PostSourceCategoryLayerType.External ? "external" : "internal";

        return $"{Source}:{layer}:{Key}";
    }
}
