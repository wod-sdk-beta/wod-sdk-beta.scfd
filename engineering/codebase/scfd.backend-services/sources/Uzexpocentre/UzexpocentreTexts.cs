using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

/// <summary>Holds why the Uzexpocentre reader refuses a page.</summary>
internal static class UzexpocentreTexts
{
    /// <summary>Holds the text for a document that is no exhibition calendar.</summary>
    internal static readonly ErrorText NotCalendar = ScfdErrorText.Of("uzexpocentre_pages.not_calendar",
        en: "The document is not the public Uzexpocentre exhibition calendar.",
        ru: "Это не общедоступный календарь выставок Uzexpocentre.",
        uz: "Bu Uzexpocentre ko'rgazmalarining ochiq taqvimi emas.");

    /// <summary>Holds the text for a calendar without content.</summary>
    internal static readonly ErrorText ContentMissing = ScfdErrorText.Of("uzexpocentre_pages.content_missing",
        en: "The exhibition calendar content is missing.",
        ru: "В календаре выставок нет содержимого.",
        uz: "Ko'rgazmalar taqvimining mazmuni yo'q.");

    /// <summary>Holds the text for a calendar without its table.</summary>
    internal static readonly ErrorText TableMissing = ScfdErrorText.Of("uzexpocentre_pages.table_missing",
        en: "The exhibition calendar table is missing.",
        ru: "В календаре выставок нет таблицы.",
        uz: "Ko'rgazmalar taqvimida jadval yo'q.");

    /// <summary>Holds the text for a calendar whose rows do not read.</summary>
    internal static readonly ErrorText RowsUnreadable = ScfdErrorText.Of("uzexpocentre_pages.rows_unreadable",
        en: "No readable exhibition rows were found.",
        ru: "Читаемых строк о выставках не найдено.",
        uz: "Ko'rgazmalarning o'qiladigan qatorlari topilmadi.");
}
