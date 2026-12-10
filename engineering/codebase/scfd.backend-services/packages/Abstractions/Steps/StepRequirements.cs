using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents a step's fetch, rendering and pacing requirements.</summary>
/// <remarks>Nothing here gets past a host's defences; a challenge, block or rate limit backs the host off.</remarks>
public sealed record StepRequirements
{
    /// <summary>Gets whether the step needs a rendering browser, for JavaScript-only pages.</summary>
    public RenderNeedType RenderNeedType { get; init; } = RenderNeedType.Never;

    /// <summary>Gets the least gap between requests to a host; the host's own pacing applies if longer.</summary>
    public TimeSpan? MinDelay { get; init; }

    /// <summary>Gets whether the worker leaves the step queued until the shared host admits the next request.</summary>
    public bool ShouldQueueAtHostPace { get; init; }

    /// <summary>Gets the pipeline's request pacing, set by the engine; null keeps the host's pacing.</summary>
    public RequestPace? Pace { get; init; }
}
