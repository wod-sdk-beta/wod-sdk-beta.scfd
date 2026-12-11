namespace WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

/// <summary>Refers to the way SCFD reads a source.</summary>
public enum PostSourceReadMethod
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
