using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Holds the error texts of the pipeline settings the Instagram adapter refuses.</summary>
internal static class InstagramPipelineErrorTexts
{
    /// <summary>Holds the text for a scope other than the source's publisher profile.</summary>
    internal static readonly ErrorText ScopeUnsupported = new("pipelines.instagram_scope_unsupported",
        "Instagram pipelines require the content source's public publisher profile URL, without query overrides or path restriction.");

    /// <summary>Holds the text for a page size outside the range.</summary>
    internal static readonly ErrorText PageSizeOutOfRange = new("pipelines.instagram_page_size_out_of_range",
        "Instagram page size must be 1–{max}.");

    /// <summary>Holds the text for a page limit outside the range.</summary>
    internal static readonly ErrorText PagesOutOfRange = new("pipelines.instagram_pages_out_of_range",
        "The Instagram run page limit must be 1–{max}.");

    /// <summary>Holds the text for a post limit outside the range.</summary>
    internal static readonly ErrorText ItemsOutOfRange = new("pipelines.instagram_items_out_of_range",
        "Instagram posts per run must be 1–{max}.");
}
