using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Maps a <see cref="PostSourceType"/> to and from the ECA <see cref="PlatformInstanceType"/>.</summary>
/// <remarks>Described in <c>engineering/architecture/real-world-model/real-world-model.md</c>.</remarks>
public static class PostSourceTypeMapping
{
    /// <summary>Maps an ECA platform to SCFD's post source type.</summary>
    /// <param name="platformInstanceType">The platform a content source publishes on.</param>
    /// <returns>The post source type of the same platform.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The platform is no defined member.</exception>
    public static PostSourceType ToPostSourceType(this PlatformInstanceType platformInstanceType) => platformInstanceType switch
    {
        PlatformInstanceType.Other => PostSourceType.Web,
        PlatformInstanceType.Telegram => PostSourceType.Telegram,
        PlatformInstanceType.Instagram => PostSourceType.Instagram,
        PlatformInstanceType.X => PostSourceType.X,
        PlatformInstanceType.Facebook => PostSourceType.Facebook,
        PlatformInstanceType.WhatsApp => PostSourceType.WhatsApp,
        PlatformInstanceType.YouTube => PostSourceType.YouTube,
        PlatformInstanceType.Threads => PostSourceType.Threads,
        PlatformInstanceType.TikTok => PostSourceType.TikTok,
        _ => throw new ArgumentOutOfRangeException(nameof(platformInstanceType), platformInstanceType, "No post source type maps to this platform."),
    };

    /// <summary>Maps SCFD's post source type to the ECA platform.</summary>
    /// <param name="postSourceType">The post source's type.</param>
    /// <returns>The platform of the same type.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The type is no defined member.</exception>
    public static PlatformInstanceType ToPlatformInstanceType(this PostSourceType postSourceType) => postSourceType switch
    {
        PostSourceType.Web => PlatformInstanceType.Other,
        PostSourceType.Telegram => PlatformInstanceType.Telegram,
        PostSourceType.Instagram => PlatformInstanceType.Instagram,
        PostSourceType.X => PlatformInstanceType.X,
        PostSourceType.Facebook => PlatformInstanceType.Facebook,
        PostSourceType.WhatsApp => PlatformInstanceType.WhatsApp,
        PostSourceType.YouTube => PlatformInstanceType.YouTube,
        PostSourceType.Threads => PlatformInstanceType.Threads,
        PostSourceType.TikTok => PlatformInstanceType.TikTok,
        _ => throw new ArgumentOutOfRangeException(nameof(postSourceType), postSourceType, "No platform maps to this post source type."),
    };
}
