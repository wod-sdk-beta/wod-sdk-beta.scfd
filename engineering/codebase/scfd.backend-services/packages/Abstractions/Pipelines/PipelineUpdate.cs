namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents changes to a pipeline's name, scope, cadence or limits.</summary>
public sealed record PipelineUpdate
{
    /// <summary>Gets the display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the complete saved URL and query parameter overrides.</summary>
    public required PipelineScope Scope { get; init; }

    /// <summary>Gets the complete cadence configuration.</summary>
    public required IReadOnlyList<ScheduleDeclaration> Schedules { get; init; }

    /// <summary>Gets the per-run limits to set.</summary>
    public PipelineLimits? Limits { get; init; }
}
