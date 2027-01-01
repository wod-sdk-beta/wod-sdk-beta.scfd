using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Holds the error texts of the pipeline settings the OLX adapter refuses.</summary>
internal static class OlxAdapterErrorTexts
{
    /// <summary>Holds the text for a start address that OLX's <c>robots.txt</c> disallows.</summary>
    internal static readonly ErrorText AddressDisallowed = new("pipelines.olx_address_disallowed",
        "OLX's robots.txt disallows this address (/*?*{fragment}); start from a category or search address without that filter.");
}
