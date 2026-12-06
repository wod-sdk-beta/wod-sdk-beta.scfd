using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Common;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers;

/// <summary>Holds the bounds and the key shape of a post publisher.</summary>
public static class PostPublisherConstants
{
    /// <summary>Holds the longest key.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>Holds the longest name.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest description.</summary>
    public const int MaxDescriptionLength = 1000;

    /// <summary>Holds the regular expression a key matches: lowercase snake_case.</summary>
    public const string KeyPattern = KeyConstants.Pattern;
}
