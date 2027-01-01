using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Anons;

/// <summary>Holds why the Anons reader refuses a page.</summary>
internal static class AnonsTexts
{
    /// <summary>Holds the text for a document that is no public page.</summary>
    internal static readonly ErrorText NotPublicHtml = new("anons_pages.not_public_html",
        "The document is not public ANONS HTML.");

    /// <summary>Holds the text for a listing that links nothing.</summary>
    internal static readonly ErrorText ListingWithoutLinks = new("anons_pages.listing_without_links",
        "The ANONS listing exposed no event or listing link.");

    /// <summary>Holds the text for an event without a title.</summary>
    internal static readonly ErrorText EventUntitled = new("anons_pages.event_untitled",
        "The ANONS event has no readable title.");
}
