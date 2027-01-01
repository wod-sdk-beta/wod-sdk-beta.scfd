using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Holds why the Afisha reader refuses a page.</summary>
internal static class AfishaTexts
{
    /// <summary>Holds the text for a document that is no public Russian page.</summary>
    internal static readonly ErrorText NotPublicHtml = new("afisha_pages.not_public_html",
        "The document is not public Russian Afisha HTML.");

    /// <summary>Holds the text for a listing that links nothing.</summary>
    internal static readonly ErrorText ListingWithoutLinks = new("afisha_pages.listing_without_links",
        "The Afisha listing exposed no article or section link.");

    /// <summary>Holds the text for an article in another language.</summary>
    internal static readonly ErrorText ArticleLanguageOther = new("afisha_pages.article_language_other",
        "The Afisha article declares a different language.");

    /// <summary>Holds the text for an article without a title.</summary>
    internal static readonly ErrorText ArticleUntitled = new("afisha_pages.article_untitled",
        "The Afisha article has no readable title.");
}
