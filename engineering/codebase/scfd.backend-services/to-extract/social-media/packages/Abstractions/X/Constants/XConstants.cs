namespace WoW.Two.Sdk.Beta.Be.SocialMedia.X.Constants;

/// <summary>Holds X constants: the host of an address and the exact form of an X account's address, <c>https://x.com/{handle}</c>.</summary>
public static class XConstants
{
    /// <summary>Holds the canonical host of X addresses.</summary>
    public const string Host = "x.com";

    /// <summary>Holds what precedes the handle in the address: <c>https://x.com/</c>. The address has no query, fragment or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds the pattern of the account's handle, the last segment of the address: 1 to 15 lowercase letters, digits or underscores.</summary>
    public const string HandlePattern = "^[a-z0-9_]{1,15}$";
}
