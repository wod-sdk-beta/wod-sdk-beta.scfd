using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.WhatsApp.Constants;

/// <summary>Holds WhatsApp constants: the address host and the exact form of a WhatsApp channel's address.</summary>
public static partial class WhatsAppConstants
{
    /// <summary>Holds the canonical host of WhatsApp addresses.</summary>
    public const string Host = "www.whatsapp.com";

    /// <summary>Holds what precedes the channel's id: <c>https://www.whatsapp.com/channel/</c>.</summary>
    public const string UrlPrefix = $"https://{Host}/channel/";

    /// <summary>Holds the channel id pattern: 20 to 30 letters or digits, of either case.</summary>
    public const string ChannelIdPattern = "^[A-Za-z0-9]{20,30}$";

    /// <summary>Matches a WhatsApp channel's id.</summary>
    [GeneratedRegex(ChannelIdPattern, RegexOptions.CultureInvariant)]
    public static partial Regex ChannelIdRegex();
}
