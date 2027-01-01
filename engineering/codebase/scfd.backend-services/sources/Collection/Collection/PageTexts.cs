using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Text;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Holds what the read of one page says when it yields nothing.</summary>
public static class PageTexts
{
    private const int ReasonLimit = 300;

    /// <summary>Holds the text for a target that is no web address.</summary>
    public static readonly ErrorText AddressNotAbsolute = new("pages.address_not_absolute",
        "The target is not an absolute HTTP URL.");

    /// <summary>Holds the text for a target outside the public routes.</summary>
    public static readonly ErrorText AddressOffRoute = new("pages.address_off_route",
        "The target is outside the source's supported public routes.");

    /// <summary>Holds the text for a missing answer that names no item.</summary>
    public static readonly ErrorText MissingUnproven = new("pages.missing_unproven",
        "The missing response did not establish the requested source identity.");

    /// <summary>Holds the text for an answer without a document.</summary>
    public static readonly ErrorText DocumentMissing = new("pages.document_missing",
        "The source answered without a document.");

    /// <summary>Holds the text for a page no reader understands.</summary>
    public static readonly ErrorText ReaderMissing = new("pages.reader_missing", "No reader understood the response.");

    /// <summary>Holds the text for a rendered page that is still empty.</summary>
    public static readonly ErrorText RenderedEmpty = new("pages.rendered_empty",
        "The rendered page still shows only a JavaScript shell.");

    /// <summary>Holds the text for a page that needs a browser.</summary>
    public static readonly ErrorText RenderNeeded = new("pages.render_needed",
        "The page exposes only a JavaScript shell; read it with a browser-rendered broker.");

    /// <summary>Holds the text for a document that cannot be parsed.</summary>
    public static readonly ErrorText Unparsed = new("pages.unparsed", "The source document could not be parsed.");

    /// <summary>Holds the text for a document its reader refused, with the reason.</summary>
    public static readonly ErrorText UnparsedBecause = new("pages.unparsed_because",
        "The source document could not be parsed: {reason}");

    /// <summary>Holds the text for a document that is not the site's public page.</summary>
    public static readonly ErrorText PublicHtmlRequired = new("pages.public_html_required", "Use public {site} HTML.");

    /// <summary>Holds the text for a site's access challenge.</summary>
    public static readonly ErrorText Challenged = new("pages.challenged", "{site} returned an access challenge.");

    /// <summary>Holds the text for an access challenge that left nothing to read.</summary>
    public static readonly ErrorText ChallengedWithoutEvidence = new("pages.challenged_no_evidence",
        "{site} returned an access challenge; no listing evidence was extracted.");

    /// <summary>Holds the text for a response that is no listing's page.</summary>
    public static readonly ErrorText DetailUnidentified = new("pages.detail_unidentified",
        "The response did not identify a listing detail page.");

    /// <summary>Holds the text for a catalog whose markup is not the known one.</summary>
    public static readonly ErrorText CatalogUnrecognized = new("pages.catalog_unrecognized",
        "The catalog markup was not recognized; the search is not confirmed empty.");

    /// <summary>Holds the text for a redirect to another ad or catalog page.</summary>
    public static readonly ErrorText AdOrCatalogRedirected = new("pages.redirected_to_other_ad_or_catalog",
        "{site} redirected to another ad or catalog page.");

    /// <summary>Holds the text for an address that is no apartment catalog or ad.</summary>
    public static readonly ErrorText ApartmentAddressRequired = new("pages.apartment_address_required",
        "Use a public {site} Tashkent apartment catalog or ad page.");

    /// <summary>Holds the text for a page of another apartment catalog.</summary>
    public static readonly ErrorText ApartmentCatalogMismatch = new("pages.apartment_catalog_mismatch",
        "The page is not the requested {site} Tashkent apartment catalog.");

    /// <summary>Holds the text for another page of a catalog than the asked one.</summary>
    public static readonly ErrorText CatalogPageOther = new("pages.catalog_page_other",
        "The {site} catalog did not return the requested page.");

    /// <summary>Holds the text for a catalog page without ads.</summary>
    public static readonly ErrorText CatalogPageEmpty = new("pages.catalog_page_empty",
        "The {site} catalog page lists no ads.");

    /// <summary>Holds the text for a page of another ad.</summary>
    public static readonly ErrorText AdUnidentified = new("pages.ad_unidentified",
        "The page did not identify the requested {site} ad.");

    /// <summary>Holds the text for a listing answer that is no JSON.</summary>
    public static readonly ErrorText ListingJsonMissing = new("pages.listing_json_missing",
        "{site} did not return listing JSON.");

    /// <summary>Says why a document could not be parsed, its reader's reason on one line within 300 characters.</summary>
    /// <param name="error">The reader's refusal, or null when it gave none.</param>
    public static string ParseFailure(AppError? error)
    {
        string text = string.Join(' ', string.Concat((error?.Message ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > ReasonLimit) text = TextExtensions.Cut(text, ReasonLimit).TrimEnd() + "…";
        if (text.Length == 0)
            return Unparsed.ToText();

        return UnparsedBecause.ToText([("reason", text)]);
    }
}
