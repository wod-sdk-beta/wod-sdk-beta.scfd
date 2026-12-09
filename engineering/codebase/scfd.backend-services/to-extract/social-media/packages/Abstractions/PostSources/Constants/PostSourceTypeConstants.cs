using System.Collections.Frozen;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;

/// <summary>Holds the rules a post source's type sets: the ways a source of each platform is read.</summary>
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

    /// <summary>Tells whether a source of the type is read by the method.</summary>
    /// <param name="type">The post source's type.</param>
    /// <param name="readMethod">The way the source is read.</param>
    /// <returns><see langword="true"/> when the type allows the read method; <see langword="false"/> for any other pair, an undefined type or an undefined read method.</returns>
    public static bool AllowsReadMethod(PostSourceType type, PostSourceReadMethod readMethod) =>
        ReadMethods.TryGetValue(type, out var allowed) && allowed.Contains(readMethod);

    private static IReadOnlySet<PostSourceReadMethod> Set(params PostSourceReadMethod[] readMethods) => readMethods.ToFrozenSet();
}
