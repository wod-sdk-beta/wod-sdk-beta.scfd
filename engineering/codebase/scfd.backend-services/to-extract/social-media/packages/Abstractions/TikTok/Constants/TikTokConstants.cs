namespace WoW.Two.Sdk.Beta.Be.SocialMedia.TikTok.Constants;

/// <summary>Holds TikTok constants: the host of an address and the exact form of a TikTok account's address, <c>https://www.tiktok.com/@{handle}</c>.</summary>
public static class TikTokConstants
{
    /// <summary>Holds the canonical host of TikTok addresses.</summary>
    public const string Host = "www.tiktok.com";

    /// <summary>Holds what precedes the handle in the address: <c>https://www.tiktok.com/@</c>. The address has no query, fragment or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/@";

    /// <summary>Holds the pattern of an account's handle, without its <c>@</c>, the last segment of the address: 2 to 24 lowercase letters, digits, periods or underscores.</summary>
    public const string HandlePattern = "^[a-z0-9._]{2,24}$";
}
