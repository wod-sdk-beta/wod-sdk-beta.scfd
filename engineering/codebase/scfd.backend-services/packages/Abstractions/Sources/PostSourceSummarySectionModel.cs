namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a section of a source summary: one pipeline and the stages it can run.</summary>
public sealed record PostSourceSummarySectionModel
{
    /// <summary>Gets the section's pipeline.</summary>
    public required Guid PipelineId { get; init; }

    /// <summary>Gets the pipeline's display name, else its listing URL, else the source's name or handle.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the listing URL the section starts from; null for the whole source.</summary>
    public string? Url { get; init; }

    /// <summary>Gets the active subscriptions that follow the section; 0 when none.</summary>
    public required int Subscribers { get; init; }

    /// <summary>Gets the section's available stages in their console order (<see cref="Pipelines.PipelineStageKinds.All"/>).</summary>
    public required IReadOnlyList<PostSourceStageSummaryModel> Stages { get; init; }
}
