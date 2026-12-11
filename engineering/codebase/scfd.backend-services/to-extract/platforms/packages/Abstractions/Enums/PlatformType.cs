namespace WoD.Sdk.Beta.Be.Platforms.Enums;

/// <summary>Specifies a platform's kind; one per platform.</summary>
public enum PlatformType
{
    /// <summary>A platform where people and brands publish to their followers: social networks, video sharing and messengers with channels.</summary>
    SocialMedia,

    /// <summary>A platform where sellers list products and buyers check out on the platform.</summary>
    Marketplace,

    /// <summary>A platform where anyone posts an ad and the deal happens off the platform.</summary>
    Classifieds,

    /// <summary>A party's own website.</summary>
    OfficialWebsite,

    /// <summary>A guide that lists events from many organizers.</summary>
    EventFeed
}
