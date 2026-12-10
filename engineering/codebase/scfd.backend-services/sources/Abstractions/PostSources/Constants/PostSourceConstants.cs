using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;

/// <summary>Holds the limits and formats of a post source declaration.</summary>
public static class PostSourceConstants
{
    /// <summary>Holds the longest allowed source key length.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>Holds the pattern for a source key.</summary>
    public const string KeyPattern = KeyConstants.SnakeCasePattern;

    /// <summary>Holds the longest allowed source name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest allowed source URL length.</summary>
    public const int MaxUrlLength = 2048;
}
