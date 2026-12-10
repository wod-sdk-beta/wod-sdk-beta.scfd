namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a source's attention status, section stages and daily activity.</summary>
public sealed record PostSourceSummaryModel
{
    /// <summary>Gets the source's identifier.</summary>
    public required Guid PostSourceId { get; init; }

    /// <summary>Gets the sections with an available stage, oldest first as the overview orders them.</summary>
    public required IReadOnlyList<PostSourceSummarySectionModel> Sections { get; init; }

    /// <summary>Gets what needs the operator, most severe first, then newest.</summary>
    public required IReadOnlyList<PostSourceAttentionModel> Attention { get; init; }

    /// <summary>Gets the UTC days with any run or new post in the last <c>Days</c> days, oldest first.</summary>
    public required IReadOnlyList<PostSourceDayActivityModel> Days { get; init; }
}
