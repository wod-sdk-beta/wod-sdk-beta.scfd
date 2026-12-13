using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;

namespace WoD.Sdk.Beta.Be.Platforms.Enums;

/// <summary>Refers to the specific product a platform is.</summary>
public enum PlatformInstanceType
{
    /// <summary>Refers to a platform that is none of the named ones, such as any website.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page, ContentSourceReadMethod.Sitemap, ContentSourceReadMethod.Feed, ContentSourceReadMethod.Api)]
    Other,

    /// <summary>Refers to Telegram.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    Telegram,

    /// <summary>Refers to Instagram.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Api)]
    Instagram,

    /// <summary>Refers to Facebook.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    Facebook,

    /// <summary>Refers to WhatsApp.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    WhatsApp,

    /// <summary>Refers to YouTube.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    YouTube,

    /// <summary>Refers to Threads.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    Threads,

    /// <summary>Refers to TikTok.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    TikTok,

    /// <summary>Refers to X, formerly Twitter.</summary>
    [PlatformReadMethods(ContentSourceReadMethod.Page)]
    X
}
