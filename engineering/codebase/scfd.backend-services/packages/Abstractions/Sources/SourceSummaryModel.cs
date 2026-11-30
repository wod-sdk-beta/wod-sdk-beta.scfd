namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents one source as its Overview tab shows it: what needs the operator, each section's stages now and
/// next, and its activity by day.</summary>
public sealed record SourceSummaryModel
{
    /// <summary>Gets the source's identifier.</summary>
    public required Guid SourceId { get; init; }

    /// <summary>Gets the sections with at least one available stage, oldest first as the overview orders them.</summary>
    public required IReadOnlyList<SourceSummarySectionModel> Sections { get; init; }

    /// <summary>Gets what needs the operator, most severe first, then newest <see cref="SourceAttentionModel.At"/> first;
    /// empty when nothing does (<see cref="SourceSummaryRules.Attention"/>).</summary>
    public required IReadOnlyList<SourceAttentionModel> Attention { get; init; }

    /// <summary>Gets the UTC days of the last <see cref="SourceSummaryRules.Days"/> with any run or new post, oldest first;
    /// a day with nothing is left out.</summary>
    public required IReadOnlyList<SourceDayActivityModel> Days { get; init; }
}
