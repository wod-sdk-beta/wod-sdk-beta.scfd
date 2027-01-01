using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

/// <summary>Holds why the Uzexpocentre reader refuses a page.</summary>
internal static class UzexpocentreTexts
{
    /// <summary>Holds the text for a document that is no exhibition calendar.</summary>
    internal static readonly ErrorText NotCalendar = new("uzexpocentre_pages.not_calendar",
        "The document is not the public Uzexpocentre exhibition calendar.");

    /// <summary>Holds the text for a calendar without content.</summary>
    internal static readonly ErrorText ContentMissing = new("uzexpocentre_pages.content_missing",
        "The exhibition calendar content is missing.");

    /// <summary>Holds the text for a calendar without its table.</summary>
    internal static readonly ErrorText TableMissing = new("uzexpocentre_pages.table_missing",
        "The exhibition calendar table is missing.");

    /// <summary>Holds the text for a calendar whose rows do not read.</summary>
    internal static readonly ErrorText RowsUnreadable = new("uzexpocentre_pages.rows_unreadable",
        "No readable exhibition rows were found.");
}
