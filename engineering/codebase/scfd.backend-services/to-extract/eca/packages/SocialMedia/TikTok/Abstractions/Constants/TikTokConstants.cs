using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.TikTok.Constants;

/// <summary>Holds TikTok constants: the address host and the exact form of a TikTok account's address.</summary>
public static partial class TikTokConstants
{
    /// <summary>Holds the canonical host of TikTok addresses.</summary>
    public const string Host = "www.tiktok.com";

    /// <summary>Holds what precedes the handle: <c>https://www.tiktok.com/@</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/@";

    /// <summary>Holds the handle pattern: 2 to 24 lowercase letters, digits, periods or underscores.</summary>
    public const string HandlePattern = "^[a-z0-9._]{2,24}$";

    /// <summary>Matches a TikTok account's handle.</summary>
    [GeneratedRegex(HandlePattern, RegexOptions.CultureInvariant)]
    public static partial Regex HandleRegex();
}
