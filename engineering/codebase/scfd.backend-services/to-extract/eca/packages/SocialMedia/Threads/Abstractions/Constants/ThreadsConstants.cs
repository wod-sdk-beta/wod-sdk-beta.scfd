using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.Threads.Constants;

/// <summary>Holds Threads constants: the address host and the exact form of a Threads account's address.</summary>
public static partial class ThreadsConstants
{
    /// <summary>Holds the canonical host of Threads addresses.</summary>
    public const string Host = "www.threads.com";

    /// <summary>Holds what precedes the handle: <c>https://www.threads.com/@</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/@";

    /// <summary>Holds the handle pattern: 1 to 30 lowercase letters, digits, periods or underscores.</summary>
    public const string HandlePattern = "^[a-z0-9._]{1,30}$";

    /// <summary>Matches a Threads account's handle.</summary>
    [GeneratedRegex(HandlePattern, RegexOptions.CultureInvariant)]
    public static partial Regex HandleRegex();
}
