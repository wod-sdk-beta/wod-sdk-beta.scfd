using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;

/// <summary>Refers to the category enum a <see cref="ContentSourceCategoryRefModel"/> points into.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ContentSourceCategoryLayerType>))]
public enum ContentSourceCategoryLayerType
{
    /// <summary>The source's own categories, as the source shows them.</summary>
    [JsonStringEnumMemberName("external")]
    External,

    /// <summary>The registry's internal categories, the curated set a product picks from.</summary>
    [JsonStringEnumMemberName("internal")]
    Internal,
}
