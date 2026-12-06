namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;

/// <summary>Explicit setup options; manual runs remain available with disabled schedules.</summary>
public sealed record OcharoSetupRequest
{
    /// <summary>Starts the six-hour capture and daily link-check cadences for newly created pipelines.</summary>
    public bool ShouldEnableSchedules { get; init; }
    /// <summary>Includes registered Instagram channels, with schedules disabled until separately configured.</summary>
    public bool ShouldIncludeInstagram { get; init; }

    /// <summary>Explicit publishers to set up. Null keeps the original preset selection.</summary>
    public IReadOnlyList<string>? PostPublisherIds { get; init; }

    /// <summary>Also provisions the tenant's <c>ocharo-events</c> selector subscription from the shipped selector file; every
    /// publisher it lists must already have a post publisher in the container.</summary>
    public bool ShouldSetSelector { get; init; }

    /// <summary>Puts the shipped selector back on an existing <c>ocharo-events</c> subscription, a change by
    /// <c>ocharo setup</c>; needs <see cref="ShouldSetSelector"/>.</summary>
    public bool ShouldResetSelector { get; init; }
}
