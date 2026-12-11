using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.Facebook.Constants;

/// <summary>Holds Facebook constants: the address host and the exact form of a page's or profile's address.</summary>
public static partial class FacebookConstants
{
    /// <summary>Holds the canonical host of Facebook addresses.</summary>
    public const string Host = "www.facebook.com";

    /// <summary>Holds what precedes the username: <c>https://www.facebook.com/</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds the username pattern: 5 to 50 lowercase letters, digits or periods.</summary>
    public const string UsernamePattern = "^[a-z0-9.]{5,50}$";

    /// <summary>Matches a Facebook page's or profile's username.</summary>
    [GeneratedRegex(UsernamePattern, RegexOptions.CultureInvariant)]
    public static partial Regex UsernameRegex();
}
