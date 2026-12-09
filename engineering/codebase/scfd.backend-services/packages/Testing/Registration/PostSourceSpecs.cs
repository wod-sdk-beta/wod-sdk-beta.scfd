using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the post source specifications a test declares.</summary>
public static class PostSourceSpecs
{
    /// <summary>Builds the specification of a source a test describes by its legacy family and handle.</summary>
    /// <param name="family">The family the source is stored under.</param>
    /// <param name="handle">The handle: a host or URL for a web family, a channel for Telegram, an account name otherwise.</param>
    /// <param name="name">The source's name; the handle when omitted.</param>
    /// <returns>A specification that passes the validator and maps back to the family and handle through
    /// <see cref="PostSourceSpecLegacy"/>; its key and publisher key are those <see cref="PostSourceKeys"/> derives from the handle.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the family is one a specification can no longer declare:
    /// <see cref="PostSourceFamily.Structured"/> reads as <see cref="PostSourceFamily.Page"/>, <see cref="PostSourceFamily.Manual"/>
    /// is the family a Web source registered as <see cref="PostSourcePermission.Restricted"/> is stored under, and
    /// <see cref="PostSourceFamily.Intake"/>, <see cref="PostSourceFamily.Link"/> and <see cref="PostSourceFamily.Listing"/>
    /// have no specification, and <see cref="PostSourceFamily.Render"/> has none either, as the reader finds a page
    /// that needs a browser while reading it.</exception>
    public static PostSourceSpec FromLegacy(PostSourceFamily family, string handle, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(handle);

        var (type, readMethod) = family switch
        {
            PostSourceFamily.Site => (PostSourceType.Web, PostSourceReadMethod.Sitemap),
            PostSourceFamily.Page => (PostSourceType.Web, PostSourceReadMethod.Page),
            PostSourceFamily.Feed => (PostSourceType.Web, PostSourceReadMethod.Feed),
            PostSourceFamily.Api => (PostSourceType.Web, PostSourceReadMethod.Api),
            PostSourceFamily.Telegram => (PostSourceType.Telegram, PostSourceReadMethod.Page),
            PostSourceFamily.Instagram => (PostSourceType.Instagram, PostSourceReadMethod.Api),
            PostSourceFamily.X => (PostSourceType.X, PostSourceReadMethod.Page),
            PostSourceFamily.Facebook => (PostSourceType.Facebook, PostSourceReadMethod.Page),
            PostSourceFamily.Whatsapp => (PostSourceType.WhatsApp, PostSourceReadMethod.Page),
            PostSourceFamily.Youtube => (PostSourceType.YouTube, PostSourceReadMethod.Page),
            PostSourceFamily.Threads => (PostSourceType.Threads, PostSourceReadMethod.Page),
            PostSourceFamily.Tiktok => (PostSourceType.TikTok, PostSourceReadMethod.Page),
            _ => throw new ArgumentOutOfRangeException(nameof(family), family, "A specification cannot declare this family."),
        };

        return new PostSourceSpec
        {
            Key = PostSourceKeys.SourceKey(handle),
            PostPublisherKey = PostSourceKeys.PublisherKey(handle),
            Name = name ?? handle,
            Type = type,
            Url = UrlOf(type, handle.Trim()),
            ReadMethod = readMethod,
        };
    }

    private static Uri UrlOf(PostSourceType type, string handle)
    {
        if (handle.Contains("://", StringComparison.Ordinal))
            return new Uri(handle);

        if (type == PostSourceType.Web)
            return new Uri($"https://{handle}/");

        var account = Uri.EscapeDataString(handle.StartsWith("tg:", StringComparison.Ordinal) ? handle[3..] : handle).Replace("%40", "@");

        return new Uri(type switch
        {
            PostSourceType.Telegram => $"https://t.me/{account.TrimStart('@')}",
            PostSourceType.Instagram => $"https://www.instagram.com/{account}/",
            PostSourceType.X => $"https://x.com/{account}",
            PostSourceType.Facebook => $"https://www.facebook.com/{account}",
            PostSourceType.WhatsApp => $"https://wa.me/{account}",
            PostSourceType.YouTube => $"https://www.youtube.com/{account}",
            PostSourceType.Threads => $"https://www.threads.net/{account}",
            _ => $"https://www.tiktok.com/{account}",
        });
    }
}
