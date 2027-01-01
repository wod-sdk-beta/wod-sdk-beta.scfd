using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Immo;

/// <summary>Holds why the Immo reader refuses a page.</summary>
internal static class ImmoTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = new("immo_pages.address_required",
        "Use a public Immo Tashkent apartment catalog, complex catalog or complex page.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = new("immo_pages.redirected",
        "Immo redirected to another catalog or complex page.");

    /// <summary>Holds the text for a page without its state.</summary>
    internal static readonly ErrorText StateMissing = new("immo_pages.state_missing",
        "The Immo page carries no readable Nuxt state.");

    /// <summary>Holds the text for a page of another address.</summary>
    internal static readonly ErrorText AddressNotRendered = new("immo_pages.address_not_rendered",
        "The Immo page did not render the requested address.");

    /// <summary>Holds the text for another page of the apartment catalog.</summary>
    internal static readonly ErrorText ApartmentPageOther = new("immo_pages.apartment_page_other",
        "The Immo apartment catalog did not return the requested page.");

    /// <summary>Holds the text for an apartment catalog page without ads.</summary>
    internal static readonly ErrorText ApartmentPageEmpty = new("immo_pages.apartment_page_empty",
        "The Immo apartment catalog page lists no Tashkent ads.");

    /// <summary>Holds the text for another page of the complex catalog.</summary>
    internal static readonly ErrorText ComplexPageOther = new("immo_pages.complex_page_other",
        "The Immo complex catalog did not return the requested page.");

    /// <summary>Holds the text for a complex catalog page without complexes.</summary>
    internal static readonly ErrorText ComplexPageEmpty = new("immo_pages.complex_page_empty",
        "The Immo complex catalog page lists no Tashkent complexes.");

    /// <summary>Holds the text for a page of another complex.</summary>
    internal static readonly ErrorText ComplexUnidentified = new("immo_pages.complex_unidentified",
        "The page did not identify the requested Immo complex.");

    /// <summary>Holds the text for a complex outside the city.</summary>
    internal static readonly ErrorText ComplexElsewhere = new("immo_pages.complex_elsewhere",
        "The Immo complex is not in Tashkent.");
}
