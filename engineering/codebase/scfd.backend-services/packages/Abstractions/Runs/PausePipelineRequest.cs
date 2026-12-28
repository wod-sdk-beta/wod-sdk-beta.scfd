namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Represents the request body for setting a pipeline's pause state.</summary>
public sealed record PausePipelineRequest
{
    /// <summary>Gets whether the pipeline should pause.</summary>
    public required bool IsPaused { get; init; }
}
