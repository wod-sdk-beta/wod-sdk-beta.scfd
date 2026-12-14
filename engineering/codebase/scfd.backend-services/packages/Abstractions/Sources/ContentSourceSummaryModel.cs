namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a source's attention status, section stages and daily activity.</summary>
public sealed record ContentSourceSummaryModel
{
    /// <summary>Gets the source's identifier.</summary>
    public required Guid ContentSourceId { get; init; }

    /// <summary>Gets the sections with an available stage, oldest first as the overview orders them.</summary>
    public required IReadOnlyList<ContentSourceSummarySectionModel> Sections { get; init; }

    /// <summary>Gets what needs the operator, most severe first, then newest.</summary>
    public required IReadOnlyList<ContentSourceAttentionModel> Attention { get; init; }

    /// <summary>Gets the UTC days with any run or new post in the last <c>Days</c> days, oldest first.</summary>
    public required IReadOnlyList<ContentSourceDayActivityModel> Days { get; init; }
}
