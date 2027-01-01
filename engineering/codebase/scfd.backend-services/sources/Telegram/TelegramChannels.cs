using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants;
using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Names a public Telegram channel as the registry, the preview page and the permalinks spell it.</summary>
public static partial class TelegramChannels
{
    /// <summary>Returns the public preview page of a channel's newest messages.</summary>
    /// <param name="username">The channel's lowercase public username.</param>
    public static string PreviewUrl(string username)
    {
        return $"https://{TelegramConstants.Host}/s/{username}";
    }

    /// <summary>Returns the preview page of the messages older than a message id.</summary>
    /// <param name="username">The channel's lowercase public username.</param>
    /// <param name="before">The smallest message id the previous page showed.</param>
    public static string PreviewUrl(string username, long before)
    {
        return $"{PreviewUrl(username)}?before={before}";
    }

    /// <summary>Returns the public permalink of one message, the credit link every item carries.</summary>
    /// <param name="username">The channel's lowercase public username.</param>
    /// <param name="id">The message id.</param>
    public static string Permalink(string username, long id)
    {
        return $"https://{TelegramConstants.Host}/{username}/{id}";
    }

    /// <summary>Reads the username out of a Telegram source's address, or out of its preview form.</summary>
    /// <param name="url">The source's address.</param>
    /// <param name="username">The lowercase username when the address is a channel's.</param>
    public static bool TryReadSource(Uri? url, out string username)
    {
        username = string.Empty;

        if (url is null || !url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length > 0
            || url.Query.Length > 0 || url.Fragment.Length > 0 || !url.IdnHost.Equals(TelegramConstants.Host, StringComparison.OrdinalIgnoreCase)
            || ChannelPath().Match(url.AbsolutePath) is not { Success: true } path)
            return false;

        string name = path.Groups["name"].Value.ToLowerInvariant();

        if (!Username().IsMatch(name))
            return false;

        username = name;
        return true;
    }

    /// <summary>Reads a preview address, <c>t.me/s/{username}</c> with an optional <c>?before={id}</c>.</summary>
    /// <param name="url">The address to read.</param>
    /// <param name="username">The lowercase username when the address is a preview page.</param>
    /// <param name="before">The message id the page lies before, or null for the newest page.</param>
    public static bool TryReadPreview(
        Uri? url,
        out string username,
        out long? before)
    {
        username = string.Empty;
        before = null;

        if (url is null || !url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length > 0
            || url.Fragment.Length > 0 || !url.IdnHost.Equals(TelegramConstants.Host, StringComparison.OrdinalIgnoreCase)
            || PreviewPath().Match(url.AbsolutePath) is not { Success: true } path)
            return false;

        string name = path.Groups["name"].Value.ToLowerInvariant();

        if (!Username().IsMatch(name))
            return false;

        if (url.Query.Length > 0)
        {
            if (BeforeQuery().Match(url.Query) is not { Success: true } query || !long.TryParse(query.Groups["id"].Value, out long id) || id < 1)
                return false;

            before = id;
        }
        username = name;
        return true;
    }

    /// <summary>Reads a registry seed: the newest preview page of one channel, with no <c>before</c> cursor.</summary>
    /// <param name="seed">The pipeline URL.</param>
    /// <param name="username">The lowercase username when the seed is a channel's preview page.</param>
    public static bool TryReadSeed(string? seed, out string username)
    {
        username = string.Empty;
        return Uri.TryCreate(seed, UriKind.Absolute, out Uri? uri) && TryReadPreview(uri, out username, out long? before) && before is null;
    }

    [GeneratedRegex(PlatformAddressShapes.TelegramHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex Username();

    [GeneratedRegex("^/(?:s/)?(?<name>[A-Za-z][A-Za-z0-9_]{3,31})/?$", RegexOptions.CultureInvariant)]
    private static partial Regex ChannelPath();

    [GeneratedRegex("^/s/(?<name>[A-Za-z][A-Za-z0-9_]{3,31})/?$", RegexOptions.CultureInvariant)]
    private static partial Regex PreviewPath();

    [GeneratedRegex("^\\?before=(?<id>[0-9]{1,12})$", RegexOptions.CultureInvariant)]
    private static partial Regex BeforeQuery();
}
