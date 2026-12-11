using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.YouTube.Constants;

/// <summary>Holds YouTube constants: the address host and the exact form of a YouTube channel's address.</summary>
public static partial class YouTubeConstants
{
    /// <summary>Holds the canonical host of YouTube addresses.</summary>
    public const string Host = "www.youtube.com";

    /// <summary>Holds what precedes the handle: <c>https://www.youtube.com/@</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/@";

    /// <summary>Holds the handle pattern: 3 to 30 lowercase letters, digits, periods, underscores or hyphens.</summary>
    public const string HandlePattern = "^[a-z0-9._-]{3,30}$";

    /// <summary>Matches a YouTube channel's handle.</summary>
    [GeneratedRegex(HandlePattern, RegexOptions.CultureInvariant)]
    public static partial Regex HandleRegex();
}
