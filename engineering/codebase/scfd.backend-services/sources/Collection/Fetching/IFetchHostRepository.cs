using WoD.Sdk.Beta.Be.Data.Postgres.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Serializes a host's fetches and keeps the host state the politeness policy reads and writes.</summary>
/// <remarks>Register your own before <c>AddSourceCollection</c> for restart-proof or shared state.</remarks>
public interface IFetchHostRepository
{
    /// <summary>Waits for the host's lock, for as long as the token allows, and returns a lease over its state.</summary>
    /// <param name="host">The lower-case IDNA host, without a trailing dot.</param>
    /// <param name="cancellationToken">Cancels the wait for the lock; nothing else ends it.</param>
    /// <returns>The lease, which releases the lock when disposed.</returns>
    Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken);
}

/// <summary>Owns a host's lock until its asynchronous disposal.</summary>
public interface IFetchHostLease : IAsyncDisposable
{
    /// <summary>Gets the host state as read at acquisition; changes persist on <see cref="SaveAsync"/>.</summary>
    FetchHostState State { get; }

    /// <summary>Persists the changes made to <see cref="State"/>.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the state is stored.</returns>
    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>Gets the stored validators of a public response, if any.</summary>
    /// <param name="url">The absolute request URL.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The validators, or <see langword="null"/> when none are stored.</returns>
    Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken);

    /// <summary>Stores the validators of a public response for the next conditional request.</summary>
    /// <param name="url">The absolute request URL.</param>
    /// <param name="validators">The validators and the bounded body to replay on a 304.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the validators are stored.</returns>
    Task SaveValidatorsAsync(
        string url,
        ResponseValidators validators,
        CancellationToken cancellationToken);
}

/// <summary>Holds a host's pacing and pause state and the robots answers of its origins.</summary>
public sealed class FetchHostState
{
    /// <summary>Gets or sets the earliest start of the next request to the host.</summary>
    public DateTimeOffset NextAllowedAt { get; set; }

    /// <summary>Gets or sets the end of the wait a <c>Retry-After</c> asked for.</summary>
    public DateTimeOffset? RetryAfterUntil { get; set; }

    /// <summary>Gets or sets the end of the pause a refusal started.</summary>
    public DateTimeOffset? PausedUntil { get; set; }

    /// <summary>Gets or sets the <c>FetchOutcome</c> name that started the pause.</summary>
    public string? PauseReason { get; set; }

    /// <summary>Gets or sets the kind of check that started the pause; null when it had none or the store keeps none.</summary>
    public ChallengeType? PauseChallengeType { get; set; }

    /// <summary>Gets or sets the number of refusals in a row; each widens the next pause.</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>Gets or sets the host's own minimum gap between requests, in milliseconds.</summary>
    public int MinimumDelayMilliseconds { get; set; } = 2000;

    /// <summary>Gets or sets the <c>Crawl-delay</c> the host's robots ask for, in seconds.</summary>
    public int? CrawlDelaySeconds { get; set; }

    /// <summary>Gets or sets the gap a refusal raised above the minimum, in milliseconds.</summary>
    public int AdaptiveDelayMilliseconds { get; set; } = 2000;

    /// <summary>Gets what the <c>robots.txt</c> of each of the host's origins answered, by origin.</summary>
    public IDictionary<string, RobotsAnswer> Robots { get; init; } = new Dictionary<string, RobotsAnswer>(StringComparer.Ordinal);
}

/// <summary>Represents what an origin's <c>robots.txt</c> answered, or the redirect its read stopped at.</summary>
/// <param name="Status">The HTTP status of the answer.</param>
/// <param name="Body">The rules, kept without their NUL characters; none while a redirect is followed.</param>
/// <param name="CachedAt">When the answer was read.</param>
/// <param name="RedirectsTo">The URL the next read asks, while a redirect is followed.</param>
/// <param name="Redirects">The redirects followed so far.</param>
public sealed record RobotsAnswer(
    int Status,
    string? Body,
    DateTimeOffset CachedAt,
    Uri? RedirectsTo,
    int Redirects)
{
    /// <summary>Gets the rules, kept without their NUL characters; none while a redirect is followed.</summary>
    public string? Body { get; init; } = StoredText.Clean(Body);
}

/// <summary>Represents a public response's validators and cached body.</summary>
/// <param name="ETag">The response's <c>ETag</c>.</param>
/// <param name="LastModified">The response's <c>Last-Modified</c>.</param>
/// <param name="Body">The decoded body a 304 replays.</param>
/// <param name="ContentType">The body's content type.</param>
public sealed record ResponseValidators(
    string? ETag,
    DateTimeOffset? LastModified,
    byte[]? Body = null,
    string? ContentType = null);
