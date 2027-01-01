using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;

/// <summary>Holds why the Joymee reader refuses a page.</summary>
internal static class JoymeeTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = new("joymee_pages.address_required",
        "Use the public Joymee rental catalog or one of its listings.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = new("joymee_pages.redirected",
        "Joymee redirected to another listing or page.");

    /// <summary>Holds the text for another page of the catalog.</summary>
    internal static readonly ErrorText CatalogPageUnidentified = new("joymee_pages.catalog_page_unidentified",
        "Joymee did not identify the requested catalog page.");

    /// <summary>Holds the text for results without ids.</summary>
    internal static readonly ErrorText ResultsWithoutIds = new("joymee_pages.results_without_ids",
        "Joymee returned listing results without IDs.");

    /// <summary>Holds the text for another listing.</summary>
    internal static readonly ErrorText ListingUnidentified = new("joymee_pages.listing_unidentified",
        "Joymee did not identify the requested listing.");

    /// <summary>Holds the text for a listing without its basic facts.</summary>
    internal static readonly ErrorText ListingIncomplete = new("joymee_pages.listing_incomplete",
        "Joymee did not state the listing's status, deal type, property type and region.");
}
