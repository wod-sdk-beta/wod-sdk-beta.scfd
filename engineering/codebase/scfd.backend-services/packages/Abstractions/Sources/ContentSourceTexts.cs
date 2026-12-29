using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the texts several source adapters declare alike.</summary>
public static class ContentSourceTexts
{
    /// <summary>Says that an adapter is ready, and that a run finds out whether the site lets it read.</summary>
    public static readonly LocalizedText CheckedDuringRuns = ScfdLocalizedText.Of(
        "The source adapter is installed. Remote access is evaluated during each run.",
        ru: "Адаптер источника установлен. Доступ к сайту проверяется при каждом запуске.",
        uz: "Manba adapteri o'rnatilgan. Saytga kirish har bir ishga tushirishda tekshiriladi.");

    /// <summary>Names a section of events.</summary>
    public static readonly LocalizedText Events = ScfdLocalizedText.Of("Events", ru: "Мероприятия", uz: "Tadbirlar");

    /// <summary>Names a venue's calendar.</summary>
    public static readonly LocalizedText VenueCalendar = ScfdLocalizedText.Of("Venue calendar", ru: "Календарь площадки", uz: "Ko'rgazma maydoni taqvimi");

    /// <summary>Names a section of apartments to rent in Tashkent.</summary>
    public static readonly LocalizedText TashkentApartmentRentals = ScfdLocalizedText.Of("Tashkent apartment rentals",
        ru: "Аренда квартир в Ташкенте", uz: "Toshkentda kvartira ijarasi");

    /// <summary>Names a section of apartments for sale in Tashkent.</summary>
    public static readonly LocalizedText TashkentApartmentSales = ScfdLocalizedText.Of("Tashkent apartment sales",
        ru: "Продажа квартир в Ташкенте", uz: "Toshkentda kvartira sotuvi");
}
