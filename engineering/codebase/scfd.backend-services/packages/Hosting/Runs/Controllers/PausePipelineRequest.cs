namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Runs.Controllers;

/// <summary>Changes a pipeline's operator pause switch.</summary>
public sealed record PausePipelineRequest
{
    /// <summary>Gets whether the pipeline should pause.</summary>
    public required bool IsPaused { get; init; }
}
