namespace WoW.Two.Sdk.Beta.Be.SocialMedia.YouTube.Constants;

/// <summary>Holds YouTube constants: the host of an address and the exact form of a YouTube channel's address, <c>https://www.youtube.com/@{handle}</c>.</summary>
public static class YouTubeConstants
{
    /// <summary>Holds the canonical host of YouTube addresses.</summary>
    public const string Host = "www.youtube.com";

    /// <summary>Holds what precedes the handle in the address: <c>https://www.youtube.com/@</c>. The address has no query, fragment or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/@";

    /// <summary>Holds the pattern of a channel's handle, without its <c>@</c>, the last segment of the address: 3 to 30 lowercase letters, digits, periods, underscores or hyphens.</summary>
    public const string HandlePattern = "^[a-z0-9._-]{3,30}$";
}
