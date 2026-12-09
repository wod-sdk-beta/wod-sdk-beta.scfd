namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Refers to the kind of obstacle that failed a read.</summary>
public enum SourceFailureGroupType
{
    /// <summary>Refers to a refusal: the host, its rules or the source's permission keeps the content out of reach.</summary>
    Blocker,

    /// <summary>Refers to a failed exchange: a connection, a timeout, an error status or an unsafe redirect.</summary>
    Network,

    /// <summary>Refers to content that is gone or cannot be used.</summary>
    Content,

    /// <summary>Refers to a missing, failed or spent means of reading: a renderer, a provider, a quota or a budget.</summary>
    Capability,
}
