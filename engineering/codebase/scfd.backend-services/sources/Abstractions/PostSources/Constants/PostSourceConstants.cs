using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;

/// <summary>Holds post source constants: the declaration limits and the vocabularies, limits and URL hosts the store and the readers share.</summary>
public static class PostSourceConstants
{
    /// <summary>Holds the longest allowed source key length.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>Holds the pattern for a source key.</summary>
    public const string KeyPattern = KeyConstants.SnakeCasePattern;

    /// <summary>Holds the longest allowed source name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest allowed source URL length.</summary>
    public const int MaxUrlLength = 2048;

    /// <summary>Holds the host of a Telegram channel's address.</summary>
    public const string TelegramHost = "t.me";

    /// <summary>Holds the host of an Instagram account's canonical address.</summary>
    public const string InstagramHost = "www.instagram.com";

    /// <summary>Holds the host of an Instagram account's address without the <c>www</c> label.</summary>
    public const string InstagramApexHost = "instagram.com";

    /// <summary>Holds the retention class a source gets unless it states one.</summary>
    public const string StandardRetentionClass = "standard";

    /// <summary>Holds the minimum configurable request gap for a host in milliseconds.</summary>
    public const int MinReadingDelayMs = 1000;

    /// <summary>Holds the maximum configurable request gap for a host in milliseconds.</summary>
    public const int MaxReadingDelayMs = 60000;

    /// <summary>Holds the gap between two requests to a host that has no stored pace, in milliseconds.</summary>
    public const int DefaultReadingDelayMs = 2000;

    /// <summary>Holds the UTC days a source overview counts new posts over, today included.</summary>
    public const int OverviewDays = 14;

    /// <summary>Holds the most posts a source's post list returns unless the caller asks for fewer.</summary>
    public const int DefaultPostsLimit = 200;

    /// <summary>Holds the most posts a source's post list may return.</summary>
    public const int MaxPostsLimit = 500;

    /// <summary>Holds the most image URLs a post in a source's post list carries.</summary>
    public const int MaxPostImages = 20;

    /// <summary>Gets the seeded retention classes.</summary>
    public static IReadOnlyList<string> RetentionClasses { get; } = ["standard", "youtube", "meta", "x", "telegram", "intake"];

    /// <summary>Gets the seeded deletion-check policies: a direct fetch with age bands, and no checks.</summary>
    public static IReadOnlyList<string> CheckPolicies { get; } = ["web-direct", "none"];
}
