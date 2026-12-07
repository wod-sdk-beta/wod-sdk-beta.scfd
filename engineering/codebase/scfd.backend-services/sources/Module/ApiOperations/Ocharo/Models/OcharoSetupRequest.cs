namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;

/// <summary>Represents an Ocharo source setup request.</summary>
public sealed record OcharoSetupRequest
{
    /// <summary>Gets whether to enable the registry's collection schedules.</summary>
    public bool ShouldEnableSchedules { get; init; }
    /// <summary>Gets whether to include Instagram channels in setup.</summary>
    public bool ShouldIncludeInstagram { get; init; }

    /// <summary>Gets the selected publisher IDs, or null for the default selection.</summary>
    public IReadOnlyList<string>? PostPublisherIds { get; init; }

    /// <summary>Gets whether to include the tenant's selector subscription in setup.</summary>
    public bool ShouldSetSelector { get; init; }

    /// <summary>Gets whether to restore the shipped subscription selector.</summary>
    public bool ShouldResetSelector { get; init; }
}
