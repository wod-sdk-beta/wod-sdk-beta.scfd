using System.Collections.Frozen;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Facebook.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Threads.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.TikTok.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.X.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.YouTube.Constants;

namespace WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;

/// <summary>Holds the rules a post source's type sets: the ways a source of each platform is read and the address shape it takes.</summary>
public static class PostSourceTypeConstants
{
    /// <summary>Holds the read methods each type allows: a Telegram source is read as a page and an Instagram source through its API;
    /// an X, Facebook, WhatsApp, YouTube, Threads or TikTok source is read as a page; a website is read as a page, through its sitemap,
    /// as a feed or through its API.</summary>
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
            [PostSourceType.Telegram] = new(TelegramConstants.UrlPrefix, string.Empty, "channel", PostSourceHandlePatterns.TelegramChannel()),
            [PostSourceType.Instagram] = new(InstagramConstants.UrlPrefix, InstagramConstants.UrlSuffix, "account", PostSourceHandlePatterns.InstagramAccount()),
            [PostSourceType.X] = new(XConstants.UrlPrefix, string.Empty, "handle", PostSourceHandlePatterns.XHandle()),
            [PostSourceType.Facebook] = new(FacebookConstants.UrlPrefix, string.Empty, "username", PostSourceHandlePatterns.FacebookUsername()),
            [PostSourceType.WhatsApp] = new(WhatsAppConstants.UrlPrefix, string.Empty, "id", PostSourceHandlePatterns.WhatsAppChannelId()),
            [PostSourceType.YouTube] = new(YouTubeConstants.UrlPrefix, string.Empty, "handle", PostSourceHandlePatterns.YouTubeHandle()),
            [PostSourceType.Threads] = new(ThreadsConstants.UrlPrefix, string.Empty, "handle", PostSourceHandlePatterns.ThreadsHandle()),
            [PostSourceType.TikTok] = new(TikTokConstants.UrlPrefix, string.Empty, "handle", PostSourceHandlePatterns.TikTokHandle()),
        }.ToFrozenDictionary();

    /// <summary>Tells whether a source of the type is read by the method.</summary>
    /// <param name="type">The post source's type.</param>
    /// <param name="readMethod">The way the source is read.</param>
    /// <returns><see langword="true"/> when the type allows the read method; <see langword="false"/> for any other pair, an undefined type or an undefined read method.</returns>
    public static bool AllowsReadMethod(PostSourceType type, PostSourceReadMethod readMethod) =>
        ReadMethods.TryGetValue(type, out var allowed) && allowed.Contains(readMethod);

    private static IReadOnlySet<PostSourceReadMethod> Set(params PostSourceReadMethod[] readMethods) => readMethods.ToFrozenSet();
}
