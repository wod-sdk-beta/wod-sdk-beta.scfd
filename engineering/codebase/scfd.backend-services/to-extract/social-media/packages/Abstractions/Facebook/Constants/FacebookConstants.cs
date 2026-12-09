namespace WoW.Two.Sdk.Beta.Be.SocialMedia.Facebook.Constants;

/// <summary>Holds Facebook constants: the host of an address and the exact form of a Facebook page's or profile's address, <c>https://www.facebook.com/{username}</c>.</summary>
public static class FacebookConstants
{
    /// <summary>Holds the canonical host of Facebook addresses.</summary>
    public const string Host = "www.facebook.com";

    /// <summary>Holds what precedes the username in the address: <c>https://www.facebook.com/</c>. The address has no query, fragment or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds the pattern of a page's or profile's username, the last segment of the address: 5 to 50 lowercase letters, digits or periods.</summary>
    public const string UsernamePattern = "^[a-z0-9.]{5,50}$";
}
