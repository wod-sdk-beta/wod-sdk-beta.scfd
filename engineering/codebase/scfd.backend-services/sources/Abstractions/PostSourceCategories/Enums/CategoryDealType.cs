using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

/// <summary>Refers to the kind of deal a source's category offers, such as OLX's long-term rent or sale of
/// apartments.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CategoryDealType>))]
public enum CategoryDealType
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
