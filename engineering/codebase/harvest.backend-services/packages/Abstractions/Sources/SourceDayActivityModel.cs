using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents one UTC day of a source's activity: the stage runs that finished and the links first seen.</summary>
public sealed record SourceDayActivityModel
{
    /// <summary>Gets the UTC day.</summary>
    public required DateOnly Day { get; init; }

    /// <summary>Gets the runs that finished that day per stage (<see cref="PipelineStageKinds.StageOf"/>); a stage with none
    /// is left out.</summary>
    public required IReadOnlyDictionary<WorkKind, int> Runs { get; init; }

    /// <summary>Gets those runs that failed.</summary>
    public required int Failed { get; init; }

    /// <summary>Gets the source's links first seen that day.</summary>
    public required int NewPosts { get; init; }
}
