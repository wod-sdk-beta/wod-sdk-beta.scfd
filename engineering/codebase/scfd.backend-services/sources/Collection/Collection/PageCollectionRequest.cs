using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection;

/// <summary>Represents a page collection request.</summary>
public sealed record PageCollectionRequest
{
    /// <summary>Gets the page URL.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the registry's readers in precedence order.</summary>
    public required IReadOnlyList<ICaptureReader> Readers { get; init; }

    /// <summary>Gets whether the page is a catalog listing.</summary>
    public bool IsListing { get; init; }

    /// <summary>Gets the registry's identifier of the expected ad.</summary>
    public string? ExternalKey { get; init; }

    /// <summary>Gets the source's optional destination policy.</summary>
    public IFetchDestinationPolicy? DestinationPolicy { get; init; }

    /// <summary>Gets the robots policy.</summary>
    public RobotsPolicy RobotsPolicy { get; init; } = RobotsPolicy.Obey;

    /// <summary>Gets the registry's minimum gap between requests to the host.</summary>
    public TimeSpan? MinDelay { get; init; }

    /// <summary>Gets the pipeline's own pace, when it fetches in parallel.</summary>
    public RequestPace? Pace { get; init; }
}
