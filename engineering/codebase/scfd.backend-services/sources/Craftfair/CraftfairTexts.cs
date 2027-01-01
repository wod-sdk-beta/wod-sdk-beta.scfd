using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

/// <summary>Holds why the Craftfair reader refuses a page.</summary>
internal static class CraftfairTexts
{
    /// <summary>Holds the text for a document that is no public event page.</summary>
    internal static readonly ErrorText NotPublicHtml = new("craftfair_pages.not_public_html",
        "The document is not public Craftfair event HTML.");

    /// <summary>Holds the text for a list without cards or its empty mark.</summary>
    internal static readonly ErrorText ListWithoutCards = new("craftfair_pages.list_without_cards",
        "The Craftfair events list exposed no event cards or explicit empty state.");

    /// <summary>Holds the text for an event page with a part missing.</summary>
    internal static readonly ErrorText DetailIncomplete = new("craftfair_pages.detail_incomplete",
        "The Craftfair event detail is missing its title or event panel.");
}
