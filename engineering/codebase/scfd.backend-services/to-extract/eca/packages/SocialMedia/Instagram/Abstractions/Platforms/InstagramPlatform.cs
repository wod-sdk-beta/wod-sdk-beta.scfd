using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Platforms.Models;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;

namespace WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Platforms;

/// <summary>Represents Instagram as a platform.</summary>
public sealed record InstagramPlatform : IPlatform
{
    /// <inheritdoc/>
    public string Key => InstagramConstants.PlatformKey;

    /// <inheritdoc/>
    public OrganizationKey OrganizationKey => new(InstagramConstants.OrganizationKey);

    /// <inheritdoc/>
    public string Name => InstagramConstants.PlatformName;

    /// <inheritdoc/>
    public Uri Url => new(PlatformAddressShapes.InstagramUrlPrefix);

    /// <inheritdoc/>
    public PlatformType Type => PlatformType.SocialMedia;

    /// <inheritdoc/>
    public PlatformInstanceType InstanceType => PlatformInstanceType.Instagram;
}
