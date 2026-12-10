namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds the request gap limits and the default for a host.</summary>
public static class ReadingPaceConstants
{
    /// <summary>Holds the minimum configurable request gap for a host in milliseconds.</summary>
    public const int MinDelayMs = 1000;

    /// <summary>Holds the maximum configurable request gap for a host in milliseconds.</summary>
    public const int MaxDelayMs = 60000;

    /// <summary>Holds the gap between two requests to a host that has no stored pace, in milliseconds.</summary>
    public const int DefaultDelayMs = 2000;
}
