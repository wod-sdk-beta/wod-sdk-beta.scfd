using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;

/// <summary>Holds why the BirBir reader refuses a page.</summary>
internal static class BirBirTexts
{
    /// <summary>Holds the text for a response that is no HTML.</summary>
    internal static readonly ErrorText NotRentalHtml = new("birbir_pages.not_rental_html",
        "Expected an HTML response from a BirBir apartment rental page.");

    /// <summary>Holds the text for a response about another listing.</summary>
    internal static readonly ErrorText IdentityChanged = new("birbir_pages.identity_changed",
        "The response changed the requested listing's identity.");

    /// <summary>Holds the text for a catalog without its grid.</summary>
    internal static readonly ErrorText GridMissing = new("birbir_pages.grid_missing",
        "The BirBir catalog did not expose its listing grid.");

    /// <summary>Holds the text for a catalog without rental links.</summary>
    internal static readonly ErrorText CatalogWithoutLinks = new("birbir_pages.catalog_without_links",
        "The catalog contained no recognizable BirBir apartment rental links.");

    /// <summary>Holds the text for a page of another listing.</summary>
    internal static readonly ErrorText ListingUnidentified = new("birbir_pages.listing_unidentified",
        "The page did not identify the requested BirBir apartment listing.");
}
