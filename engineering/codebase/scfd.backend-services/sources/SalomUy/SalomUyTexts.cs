using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Holds why the SalomUy reader refuses a page.</summary>
internal static class SalomUyTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = new("salomuy_pages.address_required",
        "Use a public SalomUy Tashkent resale catalog or apartment page.");

    /// <summary>Holds the text for a page that declares no canonical one.</summary>
    internal static readonly ErrorText CanonicalMissing = new("salomuy_pages.canonical_missing",
        "SalomUy did not declare a canonical page.");

    /// <summary>Holds the text for another listing or catalog page.</summary>
    internal static readonly ErrorText PageOther = new("salomuy_pages.page_other",
        "SalomUy returned a different listing or catalog page.");

    /// <summary>Holds the text for a response without a catalog.</summary>
    internal static readonly ErrorText CatalogMissing = new("salomuy_pages.catalog_missing",
        "SalomUy did not return a listing catalog.");

    /// <summary>Holds the text for a catalog without apartment links.</summary>
    internal static readonly ErrorText CatalogWithoutLinks = new("salomuy_pages.catalog_without_links",
        "SalomUy did not expose any recognizable apartment links.");

    /// <summary>Holds the text for a page that is no resale apartment.</summary>
    internal static readonly ErrorText ApartmentUnidentified = new("salomuy_pages.apartment_unidentified",
        "SalomUy did not identify a Tashkent resale apartment.");
}
