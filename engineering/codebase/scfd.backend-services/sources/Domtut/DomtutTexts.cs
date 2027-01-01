using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Domtut;

/// <summary>Holds why the Domtut reader refuses a page.</summary>
internal static class DomtutTexts
{
    /// <summary>Holds the text for a listing that redirected elsewhere.</summary>
    internal static readonly ErrorText RedirectedFromDetail = new("domtut_pages.redirected_from_detail",
        "The requested listing redirected away from its detail page.");

    /// <summary>Holds the text for a listing the site says is unavailable.</summary>
    internal static readonly ErrorText ListingUnavailable = new("domtut_pages.listing_unavailable",
        "Domtut says the listing is unavailable.");

    /// <summary>Holds the text for a listing without a title.</summary>
    internal static readonly ErrorText ListingUntitled = new("domtut_pages.listing_untitled",
        "The listing has no identifiable title.");

    /// <summary>Holds the text for a catalog without listings or its empty mark.</summary>
    internal static readonly ErrorText CatalogWithoutListings = new("domtut_pages.catalog_without_listings",
        "The catalog exposed no recognizable listings or explicit empty state.");
}
