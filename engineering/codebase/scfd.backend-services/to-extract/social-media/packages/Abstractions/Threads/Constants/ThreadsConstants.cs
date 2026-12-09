namespace WoW.Two.Sdk.Beta.Be.SocialMedia.Threads.Constants;

/// <summary>Holds Threads constants: the host of an address and the exact form of a Threads account's address, <c>https://www.threads.com/@{handle}</c>.</summary>
public static class ThreadsConstants
{
    /// <summary>Holds the canonical host of Threads addresses.</summary>
    public const string Host = "www.threads.com";

    /// <summary>Holds what precedes the handle in the address: <c>https://www.threads.com/@</c>. The address has no query, fragment or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/@";

    /// <summary>Holds the pattern of an account's handle, without its <c>@</c>, the last segment of the address: 1 to 30 lowercase letters, digits, periods or underscores.</summary>
    public const string HandlePattern = "^[a-z0-9._]{1,30}$";
}
