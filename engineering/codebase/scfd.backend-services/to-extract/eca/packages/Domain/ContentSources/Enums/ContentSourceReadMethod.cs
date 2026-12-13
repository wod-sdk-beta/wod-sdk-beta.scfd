namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

/// <summary>Refers to the way a content source is read.</summary>
public enum ContentSourceReadMethod
{
    /// <summary>Refers to an HTML page and the posts it links; reads JSON-LD when the page carries it.</summary>
    Page,

    /// <summary>Refers to every URL the site's sitemap lists.</summary>
    Sitemap,

    /// <summary>Refers to an RSS, Atom or ICS feed.</summary>
    Feed,

    /// <summary>Refers to a provider's API.</summary>
    Api,
}
