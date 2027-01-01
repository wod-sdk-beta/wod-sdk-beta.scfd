using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Holds what the generic readers and their steps say about a page.</summary>
internal static class ReadingTexts
{
    /// <summary>Holds the text for a response no reader recognizes.</summary>
    internal static readonly ErrorText ReaderMissing = new("pages.response_unrecognized",
        "No reader recognized this response.");

    /// <summary>Holds the text for an answer that says nothing of a known link.</summary>
    internal static readonly ErrorText AvailabilityUnproven = new("links.availability_unproven",
        "The source response did not establish the known link's availability.");

    /// <summary>Holds the text for a page that needs a browser no host has.</summary>
    internal static readonly ErrorText RendererUnbound = new("pages.renderer_unbound",
        "The page exposes only a JavaScript shell; no renderer is bound.");

    /// <summary>Holds the text for a listing without a next page.</summary>
    internal static readonly ErrorText NoContinuation = new("pages.no_continuation", "No continuation pages.");

    /// <summary>Holds the text for the next pages of a listing.</summary>
    internal static readonly ErrorText ContinuationFound = new("pages.continuation_found",
        "{count} continuation pages found.");

    /// <summary>Holds the text for a page without a sign of its availability.</summary>
    internal static readonly ErrorText AvailabilityMissing = new("links.availability_missing",
        "No availability evidence was found.");

    /// <summary>Holds the text for a known link that leads elsewhere.</summary>
    internal static readonly ErrorText LinkRedirected = new("links.redirected",
        "The known link redirected to another page; its availability is unknown.");

    /// <summary>Holds the text for a document that is not of its format.</summary>
    internal static readonly ErrorText DocumentInvalid = new("pages.document_invalid",
        "The document is not valid {format}.");
}
