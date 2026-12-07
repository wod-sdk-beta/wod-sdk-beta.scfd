namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents a pipeline's overrides for one adapter step.</summary>
public sealed record StepOverride
{
    /// <summary>Gets whether an optional step runs; the adapter's default when null.</summary>
    public bool? IsEnabled { get; init; }

    /// <summary>Gets the lane the step runs in.</summary>
    public string? Lane { get; init; }

    /// <summary>Gets the step's monthly spending cap in this pipeline (USD).</summary>
    public decimal? MaxUsdPerMonth { get; init; }
}
