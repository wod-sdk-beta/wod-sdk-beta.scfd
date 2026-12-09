namespace Scfd.Api.Pipelines.Models;

/// <summary>Represents what the store holds of one host's own pause and Retry-After, shared by every lane of the host.</summary>
internal sealed record HostStateModel
{
    /// <summary>Gets until when the host is paused, or null when it is not.</summary>
    public required DateTimeOffset? PausedUntil { get; init; }

    /// <summary>Gets until when the host asked to be left alone, or null when it did not.</summary>
    public required DateTimeOffset? RetryAfterUntil { get; init; }

    /// <summary>Gets the stored reason of the pause, or null when none is recorded.</summary>
    public required string? ReasonType { get; init; }
}
