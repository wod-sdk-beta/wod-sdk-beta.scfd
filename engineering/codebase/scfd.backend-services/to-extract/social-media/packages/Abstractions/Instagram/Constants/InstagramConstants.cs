namespace WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;

/// <summary>Holds Instagram constants: the hosts of an account's address and of the media CDNs its images come from.</summary>
public static class InstagramConstants
{
    /// <summary>Holds the host of an Instagram account's canonical address.</summary>
    public const string Host = "www.instagram.com";

    /// <summary>Holds the host of an Instagram account's address without the <c>www</c> label.</summary>
    public const string ApexHost = "instagram.com";

    /// <summary>Holds the host suffix of Instagram's media CDN, the leading dot included.</summary>
    public const string CdnHostSuffix = ".cdninstagram.com";

    /// <summary>Holds the host suffix of Meta's Facebook media CDN, the leading dot included, that Instagram images are also served from.</summary>
    public const string FacebookCdnHostSuffix = ".fbcdn.net";
}
