using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Names the kind of deal a source's category offers, such as OLX's long-term rent or sale of
/// apartments.</summary>
/// <remarks>On the wire each value is its lowercase name, such as <c>daily</c>.</remarks>
[JsonConverter(typeof(JsonStringEnumConverter<SourceDeal>))]
public enum SourceDeal
{
    /// <summary>A long-term rent, paid by the month.</summary>
    [JsonStringEnumMemberName("rent")]
    Rent,

    /// <summary>A short rent, by the day or the hour.</summary>
    [JsonStringEnumMemberName("daily")]
    Daily,

    /// <summary>A sale.</summary>
    [JsonStringEnumMemberName("sale")]
    Sale,

    /// <summary>An exchange of one property for another.</summary>
    [JsonStringEnumMemberName("exchange")]
    Exchange,
}
