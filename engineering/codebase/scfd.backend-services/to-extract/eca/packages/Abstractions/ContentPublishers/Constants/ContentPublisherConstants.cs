using System.Net.Mime;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;

/// <summary>Holds the limits and formats of a content publisher declaration.</summary>
public static class ContentPublisherConstants
{
    /// <summary>Holds the longest allowed name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest allowed description length.</summary>
    public const int MaxDescriptionLength = 1000;

    /// <summary>Holds the largest allowed logo size in bytes.</summary>
    public const int MaxLogoSizeBytes = 128 * 1024;

    /// <summary>Holds the allowed media type for a publisher logo.</summary>
    public const string LogoContentType = MediaTypeNames.Image.Svg;
}
