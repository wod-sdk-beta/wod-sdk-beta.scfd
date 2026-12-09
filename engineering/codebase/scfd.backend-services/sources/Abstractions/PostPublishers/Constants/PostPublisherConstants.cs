using System.Net.Mime;
using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;

/// <summary>Holds the limits and formats of a post publisher declaration.</summary>
public static class PostPublisherConstants
{
    /// <summary>Holds the longest allowed key length.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>Holds the longest allowed name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest allowed description length.</summary>
    public const int MaxDescriptionLength = 1000;

    /// <summary>Holds the largest allowed logo size in bytes.</summary>
    public const int MaxLogoSizeBytes = 128 * 1024;

    /// <summary>Holds the allowed media type for a publisher logo.</summary>
    public const string LogoContentType = MediaTypeNames.Image.Svg;

    /// <summary>Holds the pattern for a publisher key.</summary>
    public const string KeyPattern = KeyConstants.SnakeCasePattern;
}
