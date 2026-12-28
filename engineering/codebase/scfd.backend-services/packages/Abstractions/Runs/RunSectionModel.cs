using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Represents a listing a run was asked to collect, and what became of it.</summary>
public sealed record RunSectionModel
{
    /// <summary>Gets the listing's address.</summary>
    public required string Url { get; init; }

    /// <summary>Gets the category row the listing was asked for as; null when none is recorded for it.</summary>
    public Guid? CategoryId { get; init; }

    /// <summary>Gets what became of the listing.</summary>
    public required RunSectionStatus Status { get; init; }

    /// <summary>Gets why the run stopped, for a listing it did not read whole; null while it runs.</summary>
    public RunReasonType? StopReasonType { get; init; }

    /// <summary>Gets what a page of the listing that was not read answered; null when none answered.</summary>
    public FetchOutcomeType? FetchOutcomeType { get; init; }
}
