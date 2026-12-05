using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Keeps a run independent from subsequent registry edits.</summary>
internal sealed record FrozenRun(PipelineModel Pipeline, PostSourceModel PostSource, string AdapterKey, AdapterDescriptor Adapter)
{
    public WorkKind Kind { get; init; } = WorkKind.Capture;

    public PipelineStageOptions? Stage { get; init; }

    public string? CatalogEntry { get; init; }
}
