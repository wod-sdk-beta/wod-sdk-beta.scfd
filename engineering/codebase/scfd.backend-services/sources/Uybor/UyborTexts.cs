using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uybor;

/// <summary>Holds why the Uybor reader refuses a page.</summary>
internal static class UyborTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = new("uybor_pages.address_required",
        "Use a public Uybor Tashkent apartment catalog page.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = new("uybor_pages.redirected",
        "Uybor redirected to another catalog page.");

    /// <summary>Holds the text for a response without a catalog page.</summary>
    internal static readonly ErrorText CatalogPageMissing = new("uybor_pages.catalog_page_missing",
        "Uybor did not return a catalog page.");

    /// <summary>Holds the text for catalog items without ids.</summary>
    internal static readonly ErrorText ItemsWithoutIds = new("uybor_pages.items_without_ids",
        "Uybor returned catalog items without IDs.");
}
