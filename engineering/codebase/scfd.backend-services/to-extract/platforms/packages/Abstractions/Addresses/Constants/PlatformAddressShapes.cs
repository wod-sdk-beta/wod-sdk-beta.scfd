using System.Collections.Frozen;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Platforms.Addresses.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;

/// <summary>Holds the exact address shape a content source has on each named platform.</summary>
public static partial class PlatformAddressShapes
{
    /// <summary>Holds the canonical host of Telegram addresses.</summary>
    public const string TelegramHost = "t.me";

    /// <summary>Holds what precedes the channel in a Telegram address.</summary>
    public const string TelegramUrlPrefix = $"https://{TelegramHost}/";

    /// <summary>Holds the pattern for a Telegram channel.</summary>
    public const string TelegramHandlePattern = "^[a-z][a-z0-9_]{3,31}\\z";

    /// <summary>Holds the canonical host of Instagram addresses.</summary>
    public const string InstagramHost = "www.instagram.com";

    /// <summary>Holds what precedes the account in an Instagram address.</summary>
    public const string InstagramUrlPrefix = $"https://{InstagramHost}/";

    /// <summary>Holds what follows the account in an Instagram address: a trailing slash.</summary>
    public const string InstagramUrlSuffix = "/";

    /// <summary>Holds the pattern for an Instagram account.</summary>
    public const string InstagramHandlePattern = "^[a-z0-9._]{1,30}\\z";

    /// <summary>Holds the canonical host of X addresses.</summary>
    public const string XHost = "x.com";

    /// <summary>Holds what precedes the handle in an X address.</summary>
    public const string XUrlPrefix = $"https://{XHost}/";

    /// <summary>Holds the pattern for an X handle.</summary>
    public const string XHandlePattern = "^[a-z0-9_]{1,15}\\z";

    /// <summary>Holds the canonical host of Facebook addresses.</summary>
    public const string FacebookHost = "www.facebook.com";

    /// <summary>Holds what precedes the username in a Facebook address.</summary>
    public const string FacebookUrlPrefix = $"https://{FacebookHost}/";

    /// <summary>Holds the pattern for a Facebook username.</summary>
    public const string FacebookHandlePattern = "^[a-z0-9.]{5,50}\\z";

    /// <summary>Holds the canonical host of WhatsApp addresses.</summary>
    public const string WhatsAppHost = "www.whatsapp.com";

    /// <summary>Holds what precedes the id in a WhatsApp address.</summary>
    public const string WhatsAppUrlPrefix = $"https://{WhatsAppHost}/channel/";

    /// <summary>Holds the pattern for a WhatsApp id.</summary>
    public const string WhatsAppHandlePattern = "^[A-Za-z0-9]{20,30}\\z";

    /// <summary>Holds the canonical host of YouTube addresses.</summary>
    public const string YouTubeHost = "www.youtube.com";

    /// <summary>Holds what precedes the handle in a YouTube address.</summary>
    public const string YouTubeUrlPrefix = $"https://{YouTubeHost}/@";

    /// <summary>Holds the pattern for a YouTube handle.</summary>
    public const string YouTubeHandlePattern = "^[a-z0-9._-]{3,30}\\z";

    /// <summary>Holds the canonical host of Threads addresses.</summary>
    public const string ThreadsHost = "www.threads.com";

    /// <summary>Holds what precedes the handle in a Threads address.</summary>
    public const string ThreadsUrlPrefix = $"https://{ThreadsHost}/@";

    /// <summary>Holds the pattern for a Threads handle.</summary>
    public const string ThreadsHandlePattern = "^[a-z0-9._]{1,30}\\z";

    /// <summary>Holds the canonical host of TikTok addresses.</summary>
    public const string TikTokHost = "www.tiktok.com";

    /// <summary>Holds what precedes the handle in a TikTok address.</summary>
    public const string TikTokUrlPrefix = $"https://{TikTokHost}/@";

    /// <summary>Holds the pattern for a TikTok handle.</summary>
    public const string TikTokHandlePattern = "^[a-z0-9._]{2,24}\\z";

    /// <summary>Holds the exact address shape of each named platform.</summary>
    public static IReadOnlyDictionary<PlatformInstanceType, PlatformAddressShape> ByInstanceType { get; } =
        new Dictionary<PlatformInstanceType, PlatformAddressShape>
        {
            [PlatformInstanceType.Telegram] = new(TelegramUrlPrefix, string.Empty, "channel", TelegramRegex()),
            [PlatformInstanceType.Instagram] = new(InstagramUrlPrefix, InstagramUrlSuffix, "account", InstagramRegex()),
            [PlatformInstanceType.X] = new(XUrlPrefix, string.Empty, "handle", XRegex()),
            [PlatformInstanceType.Facebook] = new(FacebookUrlPrefix, string.Empty, "username", FacebookRegex()),
            [PlatformInstanceType.WhatsApp] = new(WhatsAppUrlPrefix, string.Empty, "id", WhatsAppRegex()),
            [PlatformInstanceType.YouTube] = new(YouTubeUrlPrefix, string.Empty, "handle", YouTubeRegex()),
            [PlatformInstanceType.Threads] = new(ThreadsUrlPrefix, string.Empty, "handle", ThreadsRegex()),
            [PlatformInstanceType.TikTok] = new(TikTokUrlPrefix, string.Empty, "handle", TikTokRegex()),
        }.ToFrozenDictionary();

    [GeneratedRegex(TelegramHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex TelegramRegex();

    [GeneratedRegex(InstagramHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex InstagramRegex();

    [GeneratedRegex(XHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex XRegex();

    [GeneratedRegex(FacebookHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex FacebookRegex();

    [GeneratedRegex(WhatsAppHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex WhatsAppRegex();

    [GeneratedRegex(YouTubeHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex YouTubeRegex();

    [GeneratedRegex(ThreadsHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex ThreadsRegex();

    [GeneratedRegex(TikTokHandlePattern, RegexOptions.CultureInvariant)]
    private static partial Regex TikTokRegex();
}
