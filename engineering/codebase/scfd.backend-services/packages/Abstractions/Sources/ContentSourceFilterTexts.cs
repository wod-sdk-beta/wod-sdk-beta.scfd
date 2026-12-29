using System.Collections.Frozen;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the names of the general filters and of their values.</summary>
public static class ContentSourceFilterTexts
{
    /// <summary>Names the filter by a publisher's own categories.</summary>
    public static readonly LocalizedText PublisherCategory = ScfdLocalizedText.Of("Publisher category", ru: "Категория издателя", uz: "Noshir turkumi");

    internal static readonly LocalizedText Type = ScfdLocalizedText.Of("Type", ru: "Тип", uz: "Turi");

    internal static readonly LocalizedText Section = ScfdLocalizedText.Of("Section", ru: "Раздел", uz: "Bo'lim");

    internal static readonly LocalizedText Language = ScfdLocalizedText.Of("Language", ru: "Язык", uz: "Til");

    internal static readonly LocalizedText Availability = ScfdLocalizedText.Of("Availability", ru: "Доступность", uz: "Mavjudligi");

    /// <summary>Names the one section of a source that is read from its root.</summary>
    internal static readonly LocalizedText WholeSource = ScfdLocalizedText.Of("Whole source", ru: "Весь источник", uz: "Butun manba");

    private static readonly FrozenDictionary<(string Filter, string Value), LocalizedText> Values = new Dictionary<(string, string), LocalizedText>
    {
        [(ContentSourcePostFilterKeys.Type, "event")] = ScfdLocalizedText.Of("Event", ru: "Мероприятие", uz: "Tadbir"),
        [(ContentSourcePostFilterKeys.Type, "listing")] = ScfdLocalizedText.Of("Listing", ru: "Объявление", uz: "E'lon"),
        [(ContentSourcePostFilterKeys.Type, "offer")] = ScfdLocalizedText.Of("Offer", ru: "Предложение", uz: "Taklif"),
        [(ContentSourcePostFilterKeys.Type, "news")] = ScfdLocalizedText.Of("News", ru: "Новость", uz: "Yangilik"),
        [(ContentSourcePostFilterKeys.Type, "promo")] = ScfdLocalizedText.Of("Promo", ru: "Акция", uz: "Aksiya"),
        [(ContentSourcePostFilterKeys.Type, "discussion")] = ScfdLocalizedText.Of("Discussion", ru: "Обсуждение", uz: "Muhokama"),
        [(ContentSourcePostFilterKeys.Type, "other")] = ScfdLocalizedText.Of("Other", ru: "Другое", uz: "Boshqa"),
        [(ContentSourcePostFilterKeys.Type, "none")] = ScfdLocalizedText.Of("None", ru: "Ничего из этого", uz: "Hech biri"),
        [(ContentSourcePostFilterKeys.Type, "unsure")] = ScfdLocalizedText.Of("Unsure", ru: "Неясно", uz: "Noaniq"),
        [(ContentSourcePostFilterKeys.Language, "ru")] = ScfdLocalizedText.Of("Russian", ru: "Русский", uz: "Rus tili"),
        [(ContentSourcePostFilterKeys.Language, "uz")] = ScfdLocalizedText.Of("Uzbek", ru: "Узбекский", uz: "O'zbek tili"),
        [(ContentSourcePostFilterKeys.Language, "en")] = ScfdLocalizedText.Of("English", ru: "Английский", uz: "Ingliz tili"),
        [(ContentSourcePostFilterKeys.Availability, "live")] = ScfdLocalizedText.Of("Live", ru: "Доступна", uz: "Mavjud"),
        [(ContentSourcePostFilterKeys.Availability, "gone")] = ScfdLocalizedText.Of("Gone", ru: "Удалена", uz: "O'chirilgan"),
    }.ToFrozenDictionary();

    /// <summary>Returns the name of a filter's value; a value without one shows itself.</summary>
    /// <param name="filter">The filter's key (<see cref="ContentSourcePostFilterKeys"/>).</param>
    /// <param name="value">The value.</param>
    internal static LocalizedText Of(string filter, string value) =>
        Values.TryGetValue((filter, value), out var text) ? text
        : filter == ContentSourcePostFilterKeys.Language ? value.ToUpperInvariant()
        : value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];
}
