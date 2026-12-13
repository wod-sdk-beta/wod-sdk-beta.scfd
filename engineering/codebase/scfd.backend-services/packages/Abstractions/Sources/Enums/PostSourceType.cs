namespace WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

/// <summary>Refers to the type of a post source: the platform it publishes on.</summary>
/// <remarks>Never rename a member: stored and sent values name it.</remarks>
public enum PostSourceType
{
    /// <summary>Refers to a website.</summary>
    Web,

    /// <summary>Refers to a Telegram channel or group.</summary>
    Telegram,

    /// <summary>Refers to an Instagram account or tag.</summary>
    Instagram,

    /// <summary>Refers to an X account or search.</summary>
    X,

    /// <summary>Refers to a Facebook page or group.</summary>
    Facebook,

    /// <summary>Refers to a WhatsApp channel or number.</summary>
    WhatsApp,

    /// <summary>Refers to a YouTube channel.</summary>
    YouTube,

    /// <summary>Refers to a Threads account.</summary>
    Threads,

    /// <summary>Refers to a TikTok account.</summary>
    TikTok,
}
