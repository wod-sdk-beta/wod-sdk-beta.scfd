using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the post source specifications a test declares.</summary>
public static class PostSourceSpecs
{
    /// <summary>Builds the specification of a website a test declares.</summary>
    /// <param name="host">The site's host name, such as <c>mstar.uz</c>.</param>
    /// <param name="readMethod">The way the site is read; a page by default.</param>
    /// <param name="name">The source's name; the host when omitted.</param>
    /// <returns>A web specification at <c>https://{host}/</c>; its key and publisher key are those <see cref="PostSourceKeys"/> derives from the host.</returns>
    public static PostSourceSpec Web(string host, PostSourceReadMethod readMethod = PostSourceReadMethod.Page, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        return Build(PostSourceType.Web, host, readMethod, name);
    }

    /// <summary>Builds the specification of a Telegram channel a test declares.</summary>
    /// <param name="channel">The channel's public username, with or without the <c>tg:</c> prefix.</param>
    /// <param name="name">The source's name; the channel when omitted.</param>
    /// <returns>A Telegram specification at <c>https://t.me/{channel}</c>, read as a page.</returns>
    public static PostSourceSpec Telegram(string channel, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return Build(PostSourceType.Telegram, channel, PostSourceReadMethod.Page, name);
    }

    /// <summary>Builds the specification of an Instagram account a test declares.</summary>
    /// <param name="account">The account's name.</param>
    /// <param name="name">The source's name; the account when omitted.</param>
    /// <returns>An Instagram specification at <c>https://www.instagram.com/{account}/</c>, read through the API.</returns>
    public static PostSourceSpec Instagram(string account, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(account);

        return Build(PostSourceType.Instagram, account, PostSourceReadMethod.Api, name);
    }

    private static PostSourceSpec Build(PostSourceType type, string handle, PostSourceReadMethod readMethod, string? name) => new()
    {
        Key = PostSourceKeys.SourceKey(handle),
        PostPublisherKey = PostSourceKeys.PublisherKey(handle),
        Name = name ?? handle,
        Type = type,
        Url = UrlOf(type, handle.Trim()),
        ReadMethod = readMethod,
    };

    private static Uri UrlOf(PostSourceType type, string handle)
    {
        if (handle.Contains("://", StringComparison.Ordinal))
            return new Uri(handle);

        if (type == PostSourceType.Web)
            return new Uri($"https://{handle}/");

        var account = Uri.EscapeDataString(handle.StartsWith("tg:", StringComparison.Ordinal) ? handle[3..] : handle).Replace("%40", "@");

        return new Uri(type switch
        {
            PostSourceType.Telegram => $"https://{TelegramConstants.Host}/{account.TrimStart('@')}",
            PostSourceType.Instagram => $"https://{InstagramConstants.Host}/{account}/",
            PostSourceType.X => $"https://x.com/{account}",
            PostSourceType.Facebook => $"https://www.facebook.com/{account}",
            PostSourceType.WhatsApp => $"https://wa.me/{account}",
            PostSourceType.YouTube => $"https://www.youtube.com/{account}",
            PostSourceType.Threads => $"https://www.threads.net/{account}",
            _ => $"https://www.tiktok.com/{account}",
        });
    }
}
