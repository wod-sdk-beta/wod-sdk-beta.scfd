namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

/// <summary>Refers to the way SCFD reads a source.</summary>
public enum PostSourceReadMethod
{
    /// <summary>An HTML page and the posts it links; reads JSON-LD when the page carries it.</summary>
    Page,

    /// <summary>Every URL the site's sitemap lists.</summary>
    Sitemap,

    /// <summary>An RSS, Atom or ICS feed.</summary>
    Feed,

    /// <summary>A provider's API.</summary>
    Api,
}
