namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Runs.Controllers;

/// <summary>Represents the request body for setting a pipeline's pause state.</summary>
public sealed record PausePipelineRequest
{
    /// <summary>Gets whether the pipeline should pause.</summary>
    public required bool IsPaused { get; init; }
}
