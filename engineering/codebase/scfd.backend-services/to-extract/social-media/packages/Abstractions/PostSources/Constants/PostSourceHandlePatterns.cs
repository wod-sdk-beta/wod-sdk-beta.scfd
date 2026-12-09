using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Facebook.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Threads.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.TikTok.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.X.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.YouTube.Constants;

namespace WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;

/// <summary>Compiles each platform's handle pattern, stated in its constants, into a regular expression.</summary>
internal static partial class PostSourceHandlePatterns
{
    /// <summary>Matches a Telegram channel's public username.</summary>
    [GeneratedRegex(TelegramConstants.ChannelPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex TelegramChannel();

    /// <summary>Matches an Instagram account's name.</summary>
    [GeneratedRegex(InstagramConstants.AccountPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex InstagramAccount();

    /// <summary>Matches an X account's handle.</summary>
    [GeneratedRegex(XConstants.HandlePattern, RegexOptions.CultureInvariant)]
    internal static partial Regex XHandle();

    /// <summary>Matches a Facebook page's or profile's username.</summary>
    [GeneratedRegex(FacebookConstants.UsernamePattern, RegexOptions.CultureInvariant)]
    internal static partial Regex FacebookUsername();

    /// <summary>Matches a WhatsApp channel's id.</summary>
    [GeneratedRegex(WhatsAppConstants.ChannelIdPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex WhatsAppChannelId();

    /// <summary>Matches a YouTube channel's handle.</summary>
    [GeneratedRegex(YouTubeConstants.HandlePattern, RegexOptions.CultureInvariant)]
    internal static partial Regex YouTubeHandle();

    /// <summary>Matches a Threads account's handle.</summary>
    [GeneratedRegex(ThreadsConstants.HandlePattern, RegexOptions.CultureInvariant)]
    internal static partial Regex ThreadsHandle();

    /// <summary>Matches a TikTok account's handle.</summary>
    [GeneratedRegex(TikTokConstants.HandlePattern, RegexOptions.CultureInvariant)]
    internal static partial Regex TikTokHandle();
}
