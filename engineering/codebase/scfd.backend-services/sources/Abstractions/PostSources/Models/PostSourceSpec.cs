using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;

/// <summary>Represents the declaration specification of a post source.</summary>
public sealed record PostSourceSpec : IHasKey
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <summary>Gets the key of the publisher that runs the source.</summary>
    public required string PostPublisherKey { get; init; }

    /// <summary>Gets the source's name; every source has one.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the source's type: the platform it publishes on.</summary>
    public required PostSourceType Type { get; init; }

    /// <summary>Gets the address the source is read from.</summary>
    /// <remarks>The address is absolute http or https, in its exact absolute form (a lowercase scheme and host, a root path, no default
    /// port, no fragment and no unescaped character), and is stored as declared. A website takes any such address; every other type
    /// takes exactly its platform's address, whose shape and handle pattern the social media constants hold:
    /// <c>https://t.me/{channel}</c> for Telegram, <c>https://www.instagram.com/{account}/</c> for Instagram, <c>https://x.com/{handle}</c> for X,
    /// <c>https://www.facebook.com/{username}</c> for Facebook, <c>https://www.whatsapp.com/channel/{id}</c> for WhatsApp,
    /// <c>https://www.youtube.com/@{handle}</c> for YouTube, <c>https://www.threads.com/@{handle}</c> for Threads and
    /// <c>https://www.tiktok.com/@{handle}</c> for TikTok.</remarks>
    public required Uri Url { get; init; }

    /// <summary>Gets the way the source is read.</summary>
    /// <remarks>The type allows it: a website is read as a page, through its sitemap, as a feed or through its API; a Telegram source,
    /// and an X, Facebook, WhatsApp, YouTube, Threads or TikTok source, as a page; an Instagram source through its API
    /// (<c>PostSourceTypeConstants.ReadMethods</c> in the social media package).</remarks>
    public required PostSourceReadMethod ReadMethod { get; init; }
}
