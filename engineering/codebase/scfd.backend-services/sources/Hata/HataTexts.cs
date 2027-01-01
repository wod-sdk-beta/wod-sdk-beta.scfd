using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Hata;

/// <summary>Holds why the Hata reader refuses a page.</summary>
internal static class HataTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = new("hata_pages.address_required",
        "Use the public HATA apartment rental catalog or a listing detail page.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = new("hata_pages.redirected",
        "HATA redirected to another listing or catalog page.");

    /// <summary>Holds the text for a catalog without rental cards.</summary>
    internal static readonly ErrorText CatalogWithoutCards = new("hata_pages.catalog_without_cards",
        "The HATA catalog response contains no identifiable rental cards.");

    /// <summary>Holds the text for a page of another apartment.</summary>
    internal static readonly ErrorText ListingUnidentified = new("hata_pages.listing_unidentified",
        "The detail did not identify the requested Tashkent rental apartment.");
}
