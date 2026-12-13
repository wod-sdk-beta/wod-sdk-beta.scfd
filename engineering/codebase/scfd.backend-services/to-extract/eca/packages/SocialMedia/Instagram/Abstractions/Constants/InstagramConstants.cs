using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;

/// <summary>Holds the Instagram constants.</summary>
public static class InstagramConstants
{
    /// <summary>Holds Instagram's platform key.</summary>
    public const string PlatformKey = "instagram";

    /// <summary>Holds the key of the organization that runs Instagram.</summary>
    public const string OrganizationKey = "meta";

    /// <summary>Holds Instagram's platform name.</summary>
    public const string PlatformName = "Instagram";

    /// <summary>Holds the host of an Instagram account's canonical address.</summary>
    public const string Host = PlatformAddressShapes.InstagramHost;

    /// <summary>Holds the host of an Instagram account's address without the <c>www</c> label.</summary>
    public const string ApexHost = "instagram.com";

    /// <summary>Holds the host suffix of Instagram's media CDN, the leading dot included.</summary>
    public const string CdnHostSuffix = ".cdninstagram.com";

    /// <summary>Holds the host suffix of the Facebook media CDN that also serves Instagram images.</summary>
    public const string FacebookCdnHostSuffix = ".fbcdn.net";
}
