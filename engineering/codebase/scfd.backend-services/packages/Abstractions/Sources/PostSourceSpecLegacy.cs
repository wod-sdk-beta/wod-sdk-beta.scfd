using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Maps a post source specification to the family, handle and posture the store keeps for the source.</summary>
/// <remarks>Temporary. The stored source still carries the legacy family, handle and posture; the registration boundary
/// (the module's declare path and the fake broker) reads them through this class. Remove it when the entity layer stores
/// the type, URL, read method, and the readers key on them.</remarks>
public static class PostSourceSpecLegacy
{
    /// <summary>Gets the family a specification is stored under.</summary>
    /// <param name="spec">The post source specification.</param>
    /// <param name="permission">The source's permission; restricted marks an import-only web source.</param>
    /// <returns>The family: manual for an import-only web source; otherwise its type's family, or on the web
    /// page, site, feed or API by the read method.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the type, or on the web the read method, is
    /// undefined.</exception>
    public static PostSourceFamily FamilyOf(PostSourceSpec spec, PostSourcePermission permission)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (IsImportOnly(spec, permission))
            return PostSourceFamily.Manual;

        return spec.Type switch
        {
            PostSourceType.Web => WebFamilyOf(spec.ReadMethod),
            PostSourceType.Telegram => PostSourceFamily.Telegram,
            PostSourceType.Instagram => PostSourceFamily.Instagram,
            PostSourceType.X => PostSourceFamily.X,
            PostSourceType.Facebook => PostSourceFamily.Facebook,
            PostSourceType.WhatsApp => PostSourceFamily.Whatsapp,
            PostSourceType.YouTube => PostSourceFamily.Youtube,
            PostSourceType.Threads => PostSourceFamily.Threads,
            PostSourceType.TikTok => PostSourceFamily.Tiktok,
            _ => throw new ArgumentOutOfRangeException(nameof(spec), spec.Type, "The type is undefined."),
        };
    }

    /// <summary>Gets the handle a specification is stored under, before the registration rules normalize it.</summary>
    /// <param name="spec">The post source specification.</param>
    /// <returns>The URL's host for a web source; <c>tg:</c> and the channel name for Telegram, without a <c>/s/</c> segment;
    /// the URL's first path segment on any other type; the key when the URL is not absolute.</returns>
    public static string HandleOf(PostSourceSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (spec.Url is not { IsAbsoluteUri: true } url)
            return spec.Key;

        if (spec.Type == PostSourceType.Web)
            return url.IdnHost;

        var segments = url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();

        if (spec.Type != PostSourceType.Telegram)
            return segments.FirstOrDefault() ?? string.Empty;

        var channel = segments is ["s", { } named, ..] ? named : segments.FirstOrDefault() ?? string.Empty;

        return PostSourceConstants.TelegramHandlePrefix + channel;
    }

    /// <summary>Gets the access posture a specification is stored under.</summary>
    /// <param name="spec">The post source specification.</param>
    /// <param name="permission">The source's permission; restricted marks an import-only web source.</param>
    /// <returns>Consented intake for an import-only web source, official for Instagram, otherwise own fetch.</returns>
    public static PostSourcePosture PostureOf(PostSourceSpec spec, PostSourcePermission permission)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (IsImportOnly(spec, permission))
            return PostSourcePosture.ConsentedIntake;

        return spec.Type == PostSourceType.Instagram ? PostSourcePosture.Official : PostSourcePosture.OwnFetch;
    }

    /// <summary>Gets whether a source stored under the family is read from the web.</summary>
    /// <param name="family">The family the source is stored under.</param>
    /// <returns><c>false</c> for a social platform's family; <c>true</c> for every other, so a named web reader
    /// claims a source by its host whichever web family stores it.</returns>
    public static bool IsWeb(PostSourceFamily family)
    {
        return family is not (PostSourceFamily.Telegram
            or PostSourceFamily.Instagram
            or PostSourceFamily.X
            or PostSourceFamily.Facebook
            or PostSourceFamily.Whatsapp
            or PostSourceFamily.Youtube
            or PostSourceFamily.Threads
            or PostSourceFamily.Tiktok);
    }

    private static bool IsImportOnly(PostSourceSpec spec, PostSourcePermission permission) =>
        permission == PostSourcePermission.Restricted && spec.Type == PostSourceType.Web;

    private static PostSourceFamily WebFamilyOf(PostSourceReadMethod readMethod) => readMethod switch
    {
        PostSourceReadMethod.Page => PostSourceFamily.Page,
        PostSourceReadMethod.Sitemap => PostSourceFamily.Site,
        PostSourceReadMethod.Feed => PostSourceFamily.Feed,
        PostSourceReadMethod.Api => PostSourceFamily.Api,
        _ => throw new ArgumentOutOfRangeException(nameof(readMethod), readMethod, "The read method is undefined."),
    };
}
