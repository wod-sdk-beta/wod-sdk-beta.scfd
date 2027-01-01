using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds why the Olx reader refuses a page.</summary>
internal static class OlxTexts
{
    /// <summary>Holds the text for an ad that redirected elsewhere.</summary>
    internal static readonly ErrorText AdRedirected = new("olx_pages.ad_redirected",
        "The requested ad redirected away from its identity.");

    /// <summary>Holds the text for an ad the site says is unavailable.</summary>
    internal static readonly ErrorText AdUnavailable = new("olx_pages.ad_unavailable",
        "OLX says the ad is unavailable.");

    /// <summary>Holds the text for an ad without a title.</summary>
    internal static readonly ErrorText AdUntitled = new("olx_pages.ad_untitled", "The ad has no identifiable title.");

    /// <summary>Holds the text for a catalog without ads or its empty mark.</summary>
    internal static readonly ErrorText CatalogWithoutAds = new("olx_pages.catalog_without_ads",
        "The catalog exposed no recognizable ads or explicit empty state.");
}
