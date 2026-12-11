using System.Collections.Frozen;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Facebook.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Threads.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.TikTok.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.WhatsApp.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.X.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.YouTube.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Models;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Constants;

/// <summary>Holds the rules a post source's type sets: its read methods and its address shape.</summary>
public static class PostSourceTypeConstants
{
    /// <summary>Holds the read methods each type allows.</summary>
    public static IReadOnlyDictionary<PostSourceType, IReadOnlySet<PostSourceReadMethod>> ReadMethods { get; } =
        new Dictionary<PostSourceType, IReadOnlySet<PostSourceReadMethod>>
        {
            [PostSourceType.Web] = Set(PostSourceReadMethod.Page, PostSourceReadMethod.Sitemap, PostSourceReadMethod.Feed, PostSourceReadMethod.Api),
            [PostSourceType.Telegram] = Set(PostSourceReadMethod.Page),
            [PostSourceType.Instagram] = Set(PostSourceReadMethod.Api),
            [PostSourceType.X] = Set(PostSourceReadMethod.Page),
            [PostSourceType.Facebook] = Set(PostSourceReadMethod.Page),
            [PostSourceType.WhatsApp] = Set(PostSourceReadMethod.Page),
            [PostSourceType.YouTube] = Set(PostSourceReadMethod.Page),
            [PostSourceType.Threads] = Set(PostSourceReadMethod.Page),
            [PostSourceType.TikTok] = Set(PostSourceReadMethod.Page),
        }.ToFrozenDictionary();

    /// <summary>Holds the exact address shape of each platform's type; a website has none.</summary>
    public static IReadOnlyDictionary<PostSourceType, PostSourceAddressShape> AddressShapes { get; } =
        new Dictionary<PostSourceType, PostSourceAddressShape>
        {
            [PostSourceType.Telegram] = new(TelegramConstants.UrlPrefix, string.Empty, "channel", TelegramConstants.ChannelRegex()),
            [PostSourceType.Instagram] = new(InstagramConstants.UrlPrefix, InstagramConstants.UrlSuffix, "account", InstagramConstants.AccountRegex()),
            [PostSourceType.X] = new(XConstants.UrlPrefix, string.Empty, "handle", XConstants.HandleRegex()),
            [PostSourceType.Facebook] = new(FacebookConstants.UrlPrefix, string.Empty, "username", FacebookConstants.UsernameRegex()),
            [PostSourceType.WhatsApp] = new(WhatsAppConstants.UrlPrefix, string.Empty, "id", WhatsAppConstants.ChannelIdRegex()),
            [PostSourceType.YouTube] = new(YouTubeConstants.UrlPrefix, string.Empty, "handle", YouTubeConstants.HandleRegex()),
            [PostSourceType.Threads] = new(ThreadsConstants.UrlPrefix, string.Empty, "handle", ThreadsConstants.HandleRegex()),
            [PostSourceType.TikTok] = new(TikTokConstants.UrlPrefix, string.Empty, "handle", TikTokConstants.HandleRegex()),
        }.ToFrozenDictionary();

    /// <summary>Tells whether a source of the type is read by the method.</summary>
    /// <param name="type">The post source's type.</param>
    /// <param name="readMethod">The way the source is read.</param>
    /// <returns><see langword="true"/> when the type allows the read method, else <see langword="false"/>.</returns>
    public static bool AllowsReadMethod(PostSourceType type, PostSourceReadMethod readMethod) =>
        ReadMethods.TryGetValue(type, out var allowed) && allowed.Contains(readMethod);

    private static IReadOnlySet<PostSourceReadMethod> Set(params PostSourceReadMethod[] readMethods) => readMethods.ToFrozenSet();
}
