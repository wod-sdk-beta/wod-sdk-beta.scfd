using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Caex;

/// <summary>Holds why the Caex reader refuses a page.</summary>
internal static class CaexTexts
{
    /// <summary>Holds the text for a document that is no venue calendar.</summary>
    internal static readonly ErrorText NotCalendar = ScfdErrorText.Of("caex_pages.not_calendar",
        en: "The document is not the public CAEx venue calendar.",
        ru: "Это не общедоступный календарь площадки CAEx.",
        uz: "Bu CAEx ko'rgazma maydonining ochiq taqvimi emas.");

    /// <summary>Holds the text for a calendar without rows or its empty mark.</summary>
    internal static readonly ErrorText CalendarEmpty = ScfdErrorText.Of("caex_pages.calendar_without_rows",
        en: "The CAEx calendar exposed no event rows or empty calendar.",
        ru: "В календаре CAEx нет ни строк мероприятий, ни отметки о пустом календаре.",
        uz: "CAEx taqvimida tadbir qatorlari ham, bo'sh taqvim belgisi ham yo'q.");

    /// <summary>Holds the text for a calendar whose rows do not read.</summary>
    internal static readonly ErrorText RowsUnreadable = ScfdErrorText.Of("caex_pages.rows_unreadable",
        en: "No readable CAEx event rows were found.",
        ru: "Читаемых строк мероприятий CAEx не найдено.",
        uz: "CAEx tadbirlarining o'qiladigan qatorlari topilmadi.");
}
