using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Caex;

/// <summary>Holds why the Caex reader refuses a page.</summary>
internal static class CaexTexts
{
    /// <summary>Holds the text for a document that is no venue calendar.</summary>
    internal static readonly ErrorText NotCalendar = new("caex_pages.not_calendar",
        "The document is not the public CAEx venue calendar.");

    /// <summary>Holds the text for a calendar without rows or its empty mark.</summary>
    internal static readonly ErrorText CalendarEmpty = new("caex_pages.calendar_without_rows",
        "The CAEx calendar exposed no event rows or empty calendar.");

    /// <summary>Holds the text for a calendar whose rows do not read.</summary>
    internal static readonly ErrorText RowsUnreadable = new("caex_pages.rows_unreadable",
        "No readable CAEx event rows were found.");
}
