using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

/// <summary>Refers to the category enum a <see cref="PostSourceCategoryRefModel"/> points into.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PostSourceCategoryLayerType>))]
public enum PostSourceCategoryLayerType
{
    /// <summary>The source's own categories, as the source shows them.</summary>
    [JsonStringEnumMemberName("external")]
    External,

    /// <summary>The registry's internal categories, the curated set a product picks from.</summary>
    [JsonStringEnumMemberName("internal")]
    Internal,
}
