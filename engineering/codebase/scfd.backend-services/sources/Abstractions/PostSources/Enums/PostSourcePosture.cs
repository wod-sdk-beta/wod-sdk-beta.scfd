namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

/// <summary>Refers to the way a post source is accessed.</summary>
public enum PostSourcePosture
{
    /// <summary>Access through the platform's official API.</summary>
    Official,

    /// <summary>Access through a licensed provider.</summary>
    LicensedProvider,

    /// <summary>Direct access to public pages.</summary>
    OwnFetch,

    /// <summary>Submissions their senders consented to.</summary>
    ConsentedIntake,
}
