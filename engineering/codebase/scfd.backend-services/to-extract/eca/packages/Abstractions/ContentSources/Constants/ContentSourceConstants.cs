namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;

/// <summary>Holds the limits of a content source declaration; the key's own rule is <see cref="Models.ContentSourceKey"/>'s.</summary>
public static class ContentSourceConstants
{
    /// <summary>Holds the longest allowed source name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest allowed source URL length.</summary>
    public const int MaxUrlLength = 2048;
}
