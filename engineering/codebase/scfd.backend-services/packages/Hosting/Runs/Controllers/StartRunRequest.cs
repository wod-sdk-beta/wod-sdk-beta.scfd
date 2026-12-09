using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Runs.Controllers;

/// <summary>Represents the request body for queuing a pipeline run.</summary>
public sealed record StartRunRequest
{
    /// <summary>Gets the pipeline identifier.</summary>
    public required Guid PipelineId { get; init; }
    /// <summary>Gets the requested work.</summary>
    public WorkType Type { get; init; } = WorkType.Capture;
}
