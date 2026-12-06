using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Names the category tree a <see cref="SourceCategoryRef"/> points into.</summary>
/// <remarks>On the wire each value is its lowercase name, such as <c>internal</c>.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<CategoryLayer>))]
public enum CategoryLayer
{
    /// <summary>The source's own tree, as the source shows it (<see cref="SourceCategoryTree"/>).</summary>
    [JsonStringEnumMemberName("external")]
    External,

    /// <summary>The source's internal tree, the curated set a product picks from (<see cref="InternalCategoryNode"/>).</summary>
    [JsonStringEnumMemberName("internal")]
    Internal,
}
