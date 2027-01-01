using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Holds why the Realting reader refuses a page.</summary>
internal static class RealtingTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = new("realting_pages.address_required",
        "Use a public Realting Tashkent catalog page or a property page.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = new("realting_pages.redirected",
        "Realting redirected to another property or catalog page.");

    /// <summary>Holds the text for a catalog without property cards.</summary>
    internal static readonly ErrorText CatalogWithoutCards = new("realting_pages.catalog_without_cards",
        "The Realting catalog response contains no identifiable property cards.");

    /// <summary>Holds the text for a page of another property.</summary>
    internal static readonly ErrorText ListingUnidentified = new("realting_pages.listing_unidentified",
        "The page did not identify the requested Realting property listing.");

    /// <summary>Holds the text for a listing outside the city.</summary>
    internal static readonly ErrorText ListingElsewhere = new("realting_pages.listing_elsewhere",
        "The listing is not in the city of Tashkent.");
}
