namespace WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

/// <summary>Holds Telegram constants: the host its channel addresses and preview pages share, and the exact form of a channel's address,
/// <c>https://t.me/{channel}</c>.</summary>
public static class TelegramConstants
{
    /// <summary>Holds the host of a Telegram channel's address, shared by its preview page and its message permalinks.</summary>
    public const string Host = "t.me";

    /// <summary>Holds what precedes the channel in its address: <c>https://t.me/</c>. The address has no <c>/s/</c> preview segment, query or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds the pattern of a channel's public username, the last segment of its address: a lowercase letter, then 3 to 31
    /// lowercase letters, digits or underscores.</summary>
    public const string ChannelPattern = "^[a-z][a-z0-9_]{3,31}$";
}
