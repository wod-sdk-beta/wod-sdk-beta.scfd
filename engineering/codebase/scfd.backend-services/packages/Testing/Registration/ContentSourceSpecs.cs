using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the content source specifications a test declares.</summary>
public static class ContentSourceSpecs
{
    /// <summary>Builds the specification of a website a test declares.</summary>
    /// <param name="host">The site's host name, such as <c>mstar.uz</c>.</param>
    /// <param name="readMethod">The way the site is read; a page by default.</param>
    /// <param name="name">The source's name; the host when omitted.</param>
    /// <returns>A web specification at <c>https://{host}/</c>, keyed by <see cref="ContentSourceKeys"/>.</returns>
    public static ContentSourceSpec Web(
        string host,
        ContentSourceReadMethod readMethod = ContentSourceReadMethod.Page,
        string? name = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        return Build(PlatformInstanceType.Other, host, readMethod, name);
    }

    /// <summary>Builds the specification of a Telegram channel a test declares.</summary>
    /// <param name="channel">The channel's public username, with or without the <c>tg:</c> prefix.</param>
    /// <param name="name">The source's name; the channel when omitted.</param>
    /// <returns>A Telegram specification at <c>https://t.me/{channel}</c>, read by Telegram's default method.</returns>
    public static ContentSourceSpec Telegram(string channel, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return Build(PlatformInstanceType.Telegram, channel, PlatformReadMethods.DefaultOf(PlatformInstanceType.Telegram), name);
    }

    /// <summary>Builds the specification of an Instagram account a test declares.</summary>
    /// <param name="account">The account's name.</param>
    /// <param name="name">The source's name; the account when omitted.</param>
    /// <returns>An Instagram specification at <c>https://www.instagram.com/{account}/</c>, read the default way.</returns>
    public static ContentSourceSpec Instagram(string account, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(account);

        return Build(PlatformInstanceType.Instagram, account, PlatformReadMethods.DefaultOf(PlatformInstanceType.Instagram), name);
    }

    /// <summary>Builds the specification of an account on another platform a test declares.</summary>
    /// <param name="platformInstanceType">The platform, other than a website, Telegram or Instagram.</param>
    /// <param name="handle">The account's handle, username or channel id, with or without a leading <c>@</c>.</param>
    /// <param name="name">The source's name; the handle when omitted.</param>
    /// <returns>A specification at the platform's exact address, read by the platform's default method.</returns>
    public static ContentSourceSpec Platform(
        PlatformInstanceType platformInstanceType,
        string handle,
        string? name = null)
    {
        ArgumentNullException.ThrowIfNull(handle);

        if (platformInstanceType is PlatformInstanceType.Other or PlatformInstanceType.Telegram or PlatformInstanceType.Instagram)
            throw new ArgumentException($"Declare a {platformInstanceType} content source with its own builder.", nameof(platformInstanceType));

        return Build(platformInstanceType, handle, PlatformReadMethods.DefaultOf(platformInstanceType), name);
    }

    private static ContentSourceSpec Build(
        PlatformInstanceType platformInstanceType,
        string handle,
        ContentSourceReadMethod readMethod,
        string? name)
    {
        return new()
        {
            Key = ContentSourceKeys.SourceKey(handle),
            ContentPublisherKey = ContentSourceKeys.PublisherKey(handle),
            Name = name ?? handle,
            PlatformInstanceType = platformInstanceType,
            Url = UrlOf(platformInstanceType, handle.Trim()),
            ReadMethod = readMethod,
        };
    }

    private static Uri UrlOf(PlatformInstanceType platformInstanceType, string handle)
    {
        if (handle.Contains("://", StringComparison.Ordinal))
            return new Uri(handle);

        if (platformInstanceType == PlatformInstanceType.Other)
            return new Uri($"https://{handle}/");

        var account = Uri.EscapeDataString(handle.StartsWith("tg:", StringComparison.Ordinal) ? handle[3..] : handle).Replace("%40", "@");

        var lower = account.TrimStart('@').ToLowerInvariant();
        var shape = PlatformAddressShapes.ByInstanceType[platformInstanceType];

        return new Uri(platformInstanceType switch
        {
            PlatformInstanceType.Telegram or PlatformInstanceType.WhatsApp => $"{shape.Prefix}{account.TrimStart('@')}{shape.Suffix}",
            PlatformInstanceType.Instagram => $"{shape.Prefix}{account}{shape.Suffix}",
            _ => $"{shape.Prefix}{lower}{shape.Suffix}",
        });
    }
}
