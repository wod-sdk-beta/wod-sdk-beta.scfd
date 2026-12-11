namespace WoD.Sdk.Beta.Be.Platforms.Enums;

/// <summary>Specifies which platform a platform is, to select its code path and service keys.</summary>
public enum PlatformInstanceType
{
    /// <summary>Any website; its platform key names the site.</summary>
    Website,

    /// <summary>Telegram.</summary>
    Telegram,

    /// <summary>Instagram.</summary>
    Instagram,

    /// <summary>Facebook.</summary>
    Facebook,

    /// <summary>WhatsApp.</summary>
    WhatsApp,

    /// <summary>YouTube.</summary>
    YouTube,

    /// <summary>Threads.</summary>
    Threads,

    /// <summary>TikTok.</summary>
    TikTok,

    /// <summary>X, formerly Twitter.</summary>
    X
}
