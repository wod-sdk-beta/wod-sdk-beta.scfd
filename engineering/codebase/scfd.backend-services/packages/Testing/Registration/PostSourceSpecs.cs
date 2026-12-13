using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the post source specifications a test declares.</summary>
public static class PostSourceSpecs
{
    /// <summary>Builds the specification of a website a test declares.</summary>
    /// <param name="host">The site's host name, such as <c>mstar.uz</c>.</param>
    /// <param name="readMethod">The way the site is read; a page by default.</param>
    /// <param name="name">The source's name; the host when omitted.</param>
    /// <returns>A web specification at <c>https://{host}/</c>, keyed by <see cref="PostSourceKeys"/>.</returns>
    public static ContentSourceSpec Web(string host, ContentSourceReadMethod readMethod = ContentSourceReadMethod.Page, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        return Build(PostSourceType.Web, host, readMethod, name);
    }

    /// <summary>Builds the specification of a Telegram channel a test declares.</summary>
    /// <param name="channel">The channel's public username, with or without the <c>tg:</c> prefix.</param>
    /// <param name="name">The source's name; the channel when omitted.</param>
    /// <returns>A Telegram specification at <c>https://t.me/{channel}</c>, read by Telegram's default method.</returns>
    public static ContentSourceSpec Telegram(string channel, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return Build(PostSourceType.Telegram, channel, PlatformReadMethods.DefaultOf(PlatformInstanceType.Telegram), name);
    }

    /// <summary>Builds the specification of an Instagram account a test declares.</summary>
    /// <param name="account">The account's name.</param>
    /// <param name="name">The source's name; the account when omitted.</param>
    /// <returns>An Instagram specification at <c>https://www.instagram.com/{account}/</c>, read the default way.</returns>
    public static ContentSourceSpec Instagram(string account, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(account);

        return Build(PostSourceType.Instagram, account, PlatformReadMethods.DefaultOf(PlatformInstanceType.Instagram), name);
    }

    /// <summary>Builds the specification of an account on another platform a test declares.</summary>
    /// <param name="type">The platform's type; not a website, a Telegram channel or an Instagram account.</param>
    /// <param name="handle">The account's handle, username or channel id, with or without a leading <c>@</c>.</param>
    /// <param name="name">The source's name; the handle when omitted.</param>
    /// <returns>A specification at the platform's exact address, read by the platform's default method.</returns>
    public static ContentSourceSpec Platform(PostSourceType type, string handle, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(handle);

        if (type is PostSourceType.Web or PostSourceType.Telegram or PostSourceType.Instagram)
            throw new ArgumentException($"Declare a {type} post source with its own builder.", nameof(type));

        return Build(type, handle, PlatformReadMethods.DefaultOf(type.ToPlatformInstanceType()), name);
    }

    private static ContentSourceSpec Build(PostSourceType type, string handle, ContentSourceReadMethod readMethod, string? name) => new()
    {
        Key = PostSourceKeys.SourceKey(handle),
        ContentPublisherKey = PostSourceKeys.PublisherKey(handle),
        Name = name ?? handle,
        PlatformInstanceType = type.ToPlatformInstanceType(),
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

        var lower = account.TrimStart('@').ToLowerInvariant();
        var shape = PlatformAddressShapes.ByInstanceType[type.ToPlatformInstanceType()];

        return new Uri(type switch
        {
            PostSourceType.Telegram or PostSourceType.WhatsApp => $"{shape.Prefix}{account.TrimStart('@')}{shape.Suffix}",
            PostSourceType.Instagram => $"{shape.Prefix}{account}{shape.Suffix}",
            _ => $"{shape.Prefix}{lower}{shape.Suffix}",
        });
    }
}
