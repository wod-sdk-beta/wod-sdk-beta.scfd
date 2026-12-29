using WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>States how the addresses of Instagram's media behave.</summary>
public static class InstagramMedia
{
    /// <summary>Gets Meta's CDN hosts, which sign every media address anew.</summary>
    public static SignedMediaHosts SignedHosts { get; } = new(PlatformInstanceType.Instagram,
        [InstagramConstants.CdnHostSuffix, InstagramConstants.FacebookCdnHostSuffix]);
}
