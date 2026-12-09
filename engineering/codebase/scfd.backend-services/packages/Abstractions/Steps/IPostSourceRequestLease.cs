namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Serializes a provider request under the run's shared host permission and pacing policy.</summary>
public interface IPostSourceRequestLease : IAsyncDisposable
{
    /// <summary>Gets whether the request may proceed: only <see cref="FetchOutcomeType.Ok"/> permits provider I/O.</summary>
    FetchOutcomeType OutcomeType { get; }

    /// <summary>Gets the remaining host pause when admission was refused.</summary>
    TimeSpan? RetryAfter { get; }

    /// <summary>Records the completed provider outcome before releasing its host reservation.</summary>
    /// <param name="outcome">The mapped provider outcome; the engine handles refusal backoff.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task CompleteAsync(FetchOutcomeType outcome, CancellationToken cancellationToken = default);

    /// <summary>Records a provider response and a requested cooldown shared by every request to the host.</summary>
    Task CompleteAsync(FetchOutcomeType outcome, TimeSpan? cooldown, CancellationToken cancellationToken)
        => CompleteAsync(outcome, cancellationToken);
}
