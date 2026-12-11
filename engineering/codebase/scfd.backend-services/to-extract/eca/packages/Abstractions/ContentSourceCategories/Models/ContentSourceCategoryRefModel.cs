using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;

/// <summary>Points at one category of one source: the source key, the layer and the category key.</summary>
/// <remarks>Described in <c>engineering/development/source-categories.md</c>. Two refs are equal when their source, layer and key match, the keys ordinally.</remarks>
public sealed record ContentSourceCategoryRefModel
{
    /// <summary>Initializes a ref.</summary>
    /// <param name="source">The content source's key, such as <c>olx_uz_website</c>.</param>
    /// <param name="layerType">The category enum the key belongs to.</param>
    /// <param name="key">The name of the category's enum member, such as <c>RealEstateApartments</c>.</param>
    /// <remarks>Checks no data; a ref read from the wire is valid only after its validator passed it.</remarks>
    [JsonConstructor]
    public ContentSourceCategoryRefModel(ContentSourceKey source, ContentSourceCategoryLayerType layerType, string key)
    {
        ArgumentNullException.ThrowIfNull(source.Value, nameof(source));
        ArgumentNullException.ThrowIfNull(key);

        Source = source;
        LayerType = layerType;
        Key = key;
    }

    /// <summary>Gets the content source's key.</summary>
    [JsonPropertyName("source")]
    public ContentSourceKey Source { get; }

    /// <summary>Gets the category enum the key belongs to.</summary>
    [JsonPropertyName("layerType")]
    public ContentSourceCategoryLayerType LayerType { get; }

    /// <summary>Gets the name of the category's enum member.</summary>
    [JsonPropertyName("key")]
    public string Key { get; }

    /// <summary>Gets the ref as <c>{source}:{layer}:{key}</c>.</summary>
    /// <returns>The ref's text.</returns>
    public override string ToString()
    {
        var layer = LayerType == ContentSourceCategoryLayerType.External ? "external" : "internal";

        return $"{Source}:{layer}:{Key}";
    }
}
