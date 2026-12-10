namespace WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

/// <summary>Holds Telegram constants: the address host and the exact form of a channel's address.</summary>
public static class TelegramConstants
{
    /// <summary>Holds the host of a channel's address, preview page and message permalinks.</summary>
    public const string Host = "t.me";

    /// <summary>Holds what precedes the channel in its address: <c>https://t.me/</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/";

    /// <summary>Holds the username pattern: a lowercase letter, then 3 to 31 letters, digits or underscores.</summary>
    public const string ChannelPattern = "^[a-z][a-z0-9_]{3,31}$";
}
