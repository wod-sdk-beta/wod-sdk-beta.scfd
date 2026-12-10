namespace WoW.Two.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants;

/// <summary>Holds WhatsApp constants: the address host and the exact form of a WhatsApp channel's address.</summary>
public static class WhatsAppConstants
{
    /// <summary>Holds the canonical host of WhatsApp addresses.</summary>
    public const string Host = "www.whatsapp.com";

    /// <summary>Holds what precedes the channel's id: <c>https://www.whatsapp.com/channel/</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/channel/";

    /// <summary>Holds the channel id pattern: 20 to 30 letters or digits, of either case.</summary>
    public const string ChannelIdPattern = "^[A-Za-z0-9]{20,30}$";
}
