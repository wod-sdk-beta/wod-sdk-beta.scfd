namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents a pipeline's per-run limits.</summary>
public sealed record PipelineLimits
{
    /// <summary>Gets the requested number of items per provider page.</summary>
    public int? PageSize { get; init; }

    /// <summary>Gets the page limit for a filtered run.</summary>
    public int? MaxPages { get; init; }

    /// <summary>Gets the item limit for a filtered run.</summary>
    public int? MaxItems { get; init; }

    /// <summary>Gets the most requests a sweep makes.</summary>
    public int? MaxRequests { get; init; }

    /// <summary>Gets the most bytes a sweep reads.</summary>
    public long? MaxBytes { get; init; }

    /// <summary>Gets the longest a sweep works; waiting for a busy lane or a paused host does not count.</summary>
    public TimeSpan? MaxDuration { get; init; }

    /// <summary>Gets the most existence probes a check run makes.</summary>
    public int? MaxProbes { get; init; }
}
