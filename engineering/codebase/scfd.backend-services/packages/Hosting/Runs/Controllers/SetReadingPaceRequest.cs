namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Runs.Controllers;

/// <summary>Represents the request body for setting a host's reading pace.</summary>
public sealed record SetReadingPaceRequest
{
    /// <summary>Gets the minimum gap between requests, in milliseconds.</summary>
    public required int MinDelayMs { get; init; }
}
