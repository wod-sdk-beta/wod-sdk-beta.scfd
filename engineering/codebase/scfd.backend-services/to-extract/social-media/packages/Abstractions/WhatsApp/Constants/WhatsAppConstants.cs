namespace WoW.Two.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants;

/// <summary>Holds WhatsApp constants: the host of an address and the exact form of a WhatsApp channel's address, <c>https://www.whatsapp.com/channel/{id}</c>.</summary>
public static class WhatsAppConstants
{
    /// <summary>Holds the canonical host of WhatsApp addresses.</summary>
    public const string Host = "www.whatsapp.com";

    /// <summary>Holds what precedes the channel's id in the address: <c>https://www.whatsapp.com/channel/</c>. The address has no query, fragment or trailing slash.</summary>
    public const string UrlPrefix = $"https://{Host}/channel/";

    /// <summary>Holds the pattern of a channel's id, kept in the case WhatsApp issues it, the last segment of the address: 20 to 30 letters or digits, of either case.</summary>
    public const string ChannelIdPattern = "^[A-Za-z0-9]{20,30}$";
}
