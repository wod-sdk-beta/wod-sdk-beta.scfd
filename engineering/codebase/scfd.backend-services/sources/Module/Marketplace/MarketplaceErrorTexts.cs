using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Holds the error texts of marketplace setup, imports and the site catalog.</summary>
internal static class MarketplaceErrorTexts
{
    /// <summary>Holds the text for an unknown marketplace profile.</summary>
    internal static readonly ErrorText ProfileNotFound = new("marketplace.profile_not_found",
        "No marketplace profile {profile}.");

    /// <summary>Holds the text for a setup that asks to issue and to rotate the key at once.</summary>
    internal static readonly ErrorText KeyActionConflict = new("marketplace.key_action_conflict",
        "Ask for issueKey or rotateKey, not both.");

    /// <summary>Holds the text for an unknown catalog entry of a marketplace site.</summary>
    internal static readonly ErrorText CatalogEntryNotFound = new("content_source_catalog.marketplace_entry_not_found",
        "No marketplace catalog entry has the key '{key}'.");

    /// <summary>Holds the text for a search that takes no imports.</summary>
    internal static readonly ErrorText ImportSearchNotFound = new("marketplace.import_search_not_found",
        "No marketplace import matches this search.");

    /// <summary>Holds the text for a listing address that is no HTTPS address on the search's marketplace.</summary>
    internal static readonly ErrorText ListingUrlOffSite = new("marketplace.listing_url_off_site",
        "Use an HTTPS listing URL on the selected marketplace.");

    /// <summary>Holds the text for a BirBir address that does not name the listing's ID.</summary>
    internal static readonly ErrorText BirBirUrlMismatch = new("marketplace.birbir_url_mismatch",
        "Use the BirBir Tashkent apartment rental URL and its matching ad ID.");

    /// <summary>Holds the text for a Domtut address that is no listing.</summary>
    internal static readonly ErrorText DomtutUrlNotListing = new("marketplace.domtut_url_not_listing",
        "Use the original Domtut listing URL.");

    /// <summary>Holds the text for an image that is no HTTPS address on the search's marketplace.</summary>
    internal static readonly ErrorText ImageUrlOffSite = new("marketplace.image_url_off_site",
        "Use HTTPS image URLs hosted by the marketplace.");

    /// <summary>Holds the text for an import into a profile that setup has not applied.</summary>
    internal static readonly ErrorText SetupMissing = new("marketplace.setup_missing",
        "Run marketplace setup before importing listings.");

    /// <summary>Holds the text for an import whose subscription is not active.</summary>
    internal static readonly ErrorText SubscriptionInactive = new("marketplace.subscription_inactive",
        "Subscription {subscriptionId} of this search is not active.");

    /// <summary>Holds the text for a source that takes no imports now.</summary>
    internal static readonly ErrorText SourceUnavailable = new("marketplace.source_unavailable",
        "The marketplace source is unavailable for imports.");

    /// <summary>Holds the text for two model processing wishes that disagree.</summary>
    internal static readonly ErrorText AiModeConflict = new("marketplace.ai_mode_conflict",
        "allowAi means model processing auto; ask for one or the other.");

    /// <summary>Holds the text for a profile without searches or with a repeated search key.</summary>
    internal static readonly ErrorText SearchesNotDistinct = new("marketplace.searches_not_distinct",
        "A marketplace profile needs one or more searches with distinct keys.");

    /// <summary>Holds the text for a search address off its marketplace.</summary>
    internal static readonly ErrorText SearchUrlOffSite = new("marketplace.search_url_off_site",
        "Search {search} must be an https URL on {host}.");

    /// <summary>Holds the text for a site the profile has no registered search on.</summary>
    internal static readonly ErrorText SiteWithoutSearches = new("marketplace.site_without_searches",
        "The profile {profile} has no registered searches on the site {site}.");

    /// <summary>Holds the text for a search whose pipeline uses AI.</summary>
    internal static readonly ErrorText PipelineEnablesAi = new("marketplace.pipeline_enables_ai",
        "The existing {search} pipeline enables AI. Review it before applying this profile.");

    /// <summary>Holds the text for a source with another AI or robots posture than the profile needs.</summary>
    internal static readonly ErrorText SourcePostureDiffers = new("marketplace.source_posture_differs",
        "The existing {site} content source has a different AI or robots posture. Review it before applying this profile.");

    /// <summary>Holds the text for an import-only site whose source reads it instead.</summary>
    internal static readonly ErrorText SourceNotImport = new("marketplace.source_not_import",
        "The existing {site} content source is not the import source.");

    /// <summary>Holds the text for a collected site whose source only takes imports.</summary>
    internal static readonly ErrorText SourceIsImport = new("marketplace.source_is_import",
        "The existing {site} content source is the import source.");

    /// <summary>Holds the text for a profile whose tenant setup has not created.</summary>
    internal static readonly ErrorText TenantMissing = new("marketplace.tenant_missing",
        "Tenant {slug} does not exist yet; run marketplace setup first.");
}
