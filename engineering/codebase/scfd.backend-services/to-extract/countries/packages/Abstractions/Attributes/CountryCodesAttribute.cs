namespace WoD.Sdk.Beta.Be.Countries.Attributes;

/// <summary>Holds a country's ISO 3166-1 codes.</summary>
/// <remarks>Goes on a member of <c>CountryType</c>; the member's name stays our own English word.</remarks>
/// <param name="alpha2">The two-letter code, such as <c>UZ</c>.</param>
/// <param name="alpha3">The three-letter code, such as <c>UZB</c>.</param>
/// <param name="numeric">The three-digit numeric code, such as <c>860</c>; a string, so <c>004</c> keeps its zeros.</param>
[AttributeUsage(AttributeTargets.Field)]
public sealed class CountryCodesAttribute(
    string alpha2,
    string alpha3,
    string numeric) : Attribute
{
    /// <summary>Gets the country's two-letter ISO 3166-1 code.</summary>
    public string Alpha2 { get; } = alpha2;

    /// <summary>Gets the country's three-letter ISO 3166-1 code.</summary>
    public string Alpha3 { get; } = alpha3;

    /// <summary>Gets the country's three-digit ISO 3166-1 numeric code, zero-padded.</summary>
    public string Numeric { get; } = numeric;
}
