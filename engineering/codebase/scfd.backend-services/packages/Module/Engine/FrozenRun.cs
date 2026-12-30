using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Represents a run's frozen configuration.</summary>
internal sealed record FrozenRun(
    PipelineModel Pipeline,
    ContentSourceModel ContentSource,
    string AdapterKey,
    AdapterDescriptor Adapter)
{
    public WorkType Type { get; init; } = WorkType.Capture;

    public PipelineStageOptions? Stage { get; init; }

    public string? CatalogEntry { get; init; }

    /// <summary>Gets the address of the pipeline's listing the run was queued to collect; null when it collects none.</summary>
    public string? SectionUrl { get; init; }

    /// <summary>Gets what the pipeline's plan target selects; null for a pipeline no plan declared.</summary>
    public PipelineTargetSelection? Selection { get; init; }
}
