namespace WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;

/// <summary>Refers to what a search hit is.</summary>
public enum PostSearchHitType
{
    /// <summary>Refers to a post no extraction named a kind for.</summary>
    Unknown,

    /// <summary>Refers to an event.</summary>
    Event,

    /// <summary>Refers to a marketplace listing.</summary>
    Listing,

    /// <summary>Refers to an offer.</summary>
    Offer,

    /// <summary>Refers to news.</summary>
    News,

    /// <summary>Refers to a promotion.</summary>
    Promo,

    /// <summary>Refers to a discussion.</summary>
    Discussion,

    /// <summary>Refers to anything else.</summary>
    Other,
}
