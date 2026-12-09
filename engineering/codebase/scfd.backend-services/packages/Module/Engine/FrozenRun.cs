using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Represents a run's frozen configuration.</summary>
internal sealed record FrozenRun(PipelineModel Pipeline, PostSourceModel PostSource, string AdapterKey, AdapterDescriptor Adapter)
{
    public WorkType Type { get; init; } = WorkType.Capture;

    public PipelineStageOptions? Stage { get; init; }

    public string? CatalogEntry { get; init; }
}
