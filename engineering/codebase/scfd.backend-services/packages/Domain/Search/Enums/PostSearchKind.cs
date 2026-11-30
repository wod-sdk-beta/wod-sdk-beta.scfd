namespace WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;

/// <summary>Refers to the stored post kinds and tagged classifications available in search.</summary>
public enum PostSearchKind
{
    /// <summary>An event.</summary>
    Event,

    /// <summary>A marketplace listing.</summary>
    Listing,

    /// <summary>An offer.</summary>
    Offer,

    /// <summary>A news post.</summary>
    News,

    /// <summary>A promotion.</summary>
    Promo,

    /// <summary>A discussion.</summary>
    Discussion,

    /// <summary>A post stored with the remaining kind.</summary>
    Other,

    /// <summary>A post tagged as neither an event nor a listing.</summary>
    None,

    /// <summary>A post whose tagged classification is uncertain.</summary>
    Unsure,
}
