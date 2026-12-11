using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;

/// <summary>Holds Instagram constants: the account and CDN hosts and the exact form of an account's address.</summary>
public static partial class InstagramConstants
{
    /// <summary>Holds Instagram's platform key.</summary>
    public const string PlatformKey = "instagram";

    /// <summary>Holds the key of the organization that runs Instagram.</summary>
    public const string OrganizationKey = "meta";

    /// <summary>Holds Instagram's platform name.</summary>
    public const string PlatformName = "Instagram";

    /// <summary>Holds the host of an Instagram account's canonical address.</summary>
    public const string Host = "www.instagram.com";

    /// <summary>Holds the host of an Instagram account's address without the <c>www</c> label.</summary>
    public const string ApexHost = "instagram.com";

    /// <summary>Holds the host suffix of Instagram's media CDN, the leading dot included.</summary>
    public const string CdnHostSuffix = ".cdninstagram.com";

    /// <summary>Holds the host suffix of the Facebook media CDN that also serves Instagram images.</summary>
    public const string FacebookCdnHostSuffix = ".fbcdn.net";

    /// <summary>Holds what precedes the account in its address: <c>https://www.instagram.com/</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds what follows the account in its address: a trailing slash, with no query.</summary>
    public const string UrlSuffix = "/";

    /// <summary>Holds the account name pattern: 1 to 30 lowercase letters, digits, periods or underscores.</summary>
    public const string AccountPattern = "^[a-z0-9._]{1,30}$";

    /// <summary>Matches an Instagram account's name.</summary>
    [GeneratedRegex(AccountPattern, RegexOptions.CultureInvariant)]
    public static partial Regex AccountRegex();
}
