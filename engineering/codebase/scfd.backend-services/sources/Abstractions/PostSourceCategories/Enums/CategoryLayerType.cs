using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

/// <summary>Refers to the category enum a <see cref="PostSourceCategoryRef"/> points into.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CategoryLayerType>))]
public enum CategoryLayerType
{
    /// <summary>The source's own categories, as the source shows them (<see cref="ExternalCategory{TCategory}"/>).</summary>
    [JsonStringEnumMemberName("external")]
    External,

    /// <summary>The registry's internal categories, the curated set a product picks from (<see cref="InternalCategory{TCategory}"/>).</summary>
    [JsonStringEnumMemberName("internal")]
    Internal,
}
