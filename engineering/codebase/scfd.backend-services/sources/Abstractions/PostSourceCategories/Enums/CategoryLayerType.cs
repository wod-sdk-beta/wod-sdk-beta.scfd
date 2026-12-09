using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

/// <summary>Refers to the category tree a <see cref="PostSourceCategoryRef"/> points into.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CategoryLayerType>))]
public enum CategoryLayerType
{
    /// <summary>The source's own tree, as the source shows it (<see cref="ExternalCategoryTree"/>).</summary>
    [JsonStringEnumMemberName("external")]
    External,

    /// <summary>The source's internal tree, the curated set a product picks from (<see cref="InternalCategorySpec"/>).</summary>
    [JsonStringEnumMemberName("internal")]
    Internal,
}
