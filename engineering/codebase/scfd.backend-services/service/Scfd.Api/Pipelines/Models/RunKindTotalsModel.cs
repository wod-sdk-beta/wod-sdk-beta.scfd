namespace Scfd.Api.Pipelines.Models;

/// <summary>Represents what a pipeline's runs of one work kind used in a window: their count, requests and bytes.</summary>
internal sealed record RunKindTotalsModel
{
    /// <summary>Gets the work kind as stored; text naming no kind stays as written.</summary>
    public required string Kind { get; init; }

    /// <summary>Gets the runs of the kind.</summary>
    public required long Runs { get; init; }

    /// <summary>Gets the requests the runs made.</summary>
    public required long Requests { get; init; }

    /// <summary>Gets the bytes the runs fetched.</summary>
    public required long Bytes { get; init; }
}
