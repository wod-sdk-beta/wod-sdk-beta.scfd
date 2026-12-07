namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents the configured limits for a source step.</summary>
public sealed record StepCapabilityPolicy
{
    /// <summary>Gets the step's lane.</summary>
    public string? Lane { get; init; }

    /// <summary>Gets the step's monthly spending cap (USD).</summary>
    public decimal? MaxUsdPerMonth { get; init; }
}
