using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.X.Constants;

/// <summary>Holds X constants: the address host and the exact form of an X account's address.</summary>
public static partial class XConstants
{
    /// <summary>Holds the canonical host of X addresses.</summary>
    public const string Host = "x.com";

    /// <summary>Holds what precedes the handle: <c>https://x.com/</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds the handle pattern: 1 to 15 lowercase letters, digits or underscores.</summary>
    public const string HandlePattern = "^[a-z0-9_]{1,15}$";

    /// <summary>Matches an X account's handle.</summary>
    [GeneratedRegex(HandlePattern, RegexOptions.CultureInvariant)]
    public static partial Regex HandleRegex();
}
