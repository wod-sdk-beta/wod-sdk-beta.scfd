using System.Collections.Frozen;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the names of the general filters and of their values.</summary>
public static class ContentSourceFilterTexts
{
    /// <summary>Names the filter by a publisher's own categories.</summary>
    public const string PublisherCategory = "Publisher category";

    internal const string Type = "Type";

    internal const string Section = "Section";

    internal const string Language = "Language";

    internal const string Availability = "Availability";

    /// <summary>Names the one section of a source that is read from its root.</summary>
    internal const string WholeSource = "Whole source";

    private static readonly FrozenDictionary<(string Filter, string Value), string> Values = new Dictionary<(string, string), string>
    {
        [(ContentSourcePostFilterKeys.Type, "event")] = "Event",
        [(ContentSourcePostFilterKeys.Type, "listing")] = "Listing",
        [(ContentSourcePostFilterKeys.Type, "offer")] = "Offer",
        [(ContentSourcePostFilterKeys.Type, "news")] = "News",
        [(ContentSourcePostFilterKeys.Type, "promo")] = "Promo",
        [(ContentSourcePostFilterKeys.Type, "discussion")] = "Discussion",
        [(ContentSourcePostFilterKeys.Type, "other")] = "Other",
        [(ContentSourcePostFilterKeys.Type, "none")] = "None",
        [(ContentSourcePostFilterKeys.Type, "unsure")] = "Unsure",
        [(ContentSourcePostFilterKeys.Language, "ru")] = "Russian",
        [(ContentSourcePostFilterKeys.Language, "uz")] = "Uzbek",
        [(ContentSourcePostFilterKeys.Language, "en")] = "English",
        [(ContentSourcePostFilterKeys.Availability, "live")] = "Live",
        [(ContentSourcePostFilterKeys.Availability, "gone")] = "Gone",
    }.ToFrozenDictionary();

    /// <summary>Returns the name of a filter's value; a value without one shows itself.</summary>
    /// <param name="filter">The filter's key (<see cref="ContentSourcePostFilterKeys"/>).</param>
    /// <param name="value">The value.</param>
    internal static string Of(string filter, string value)
    {
        return Values.TryGetValue((filter, value), out var text) ? text
            : filter == ContentSourcePostFilterKeys.Language ? value.ToUpperInvariant()
            : value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];
    }
}
