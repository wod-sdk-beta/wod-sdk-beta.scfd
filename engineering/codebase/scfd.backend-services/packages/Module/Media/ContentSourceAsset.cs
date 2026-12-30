using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Represents a source asset queued for archival.</summary>
internal sealed record ContentSourceAsset(
    Guid Id,
    Guid ContentSourceId,
    bool IsFavicon,
    string Url,
    string Host,
    PlatformInstanceType PlatformInstanceType);
