namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Serializes a host's fetches and keeps the host state the fetcher's politeness policy reads and writes.</summary>
/// <remarks>A lease holds the host's lock until it is disposed. An unpaced request keeps one lease through its robots read, its
/// wait, its request and its reply; a paced request (<c>RequestPace</c>) holds one only to reserve its start time and again,
/// briefly, to record its result, and sends outside the lock. <see cref="InMemoryFetchHostRepository"/> is the default; a host that
/// needs the state to survive restarts or to be shared by workers registers its own repository before <c>AddSourceCollection</c>.</remarks>
public interface IFetchHostRepository
{
    /// <summary>Waits for the host's lock and returns a lease over its state.</summary>
    /// <param name="host">The lower-case IDNA host, without a trailing dot.</param>
    /// <param name="cancellationToken">Cancels the wait for the lock.</param>
    /// <returns>The lease, which releases the lock when disposed.</returns>
    Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken);
}

/// <summary>Owns a host's lock until its asynchronous disposal.</summary>
public interface IFetchHostLease : IAsyncDisposable
{
    /// <summary>Gets the host state, read when the lease was acquired; changes persist on <see cref="SaveAsync"/>.</summary>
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
    Task SaveValidatorsAsync(string url, ResponseValidators validators, CancellationToken cancellationToken);
}

/// <summary>Holds a host's pacing, pause and permission state and its cached robots data.</summary>
public sealed class FetchHostState
{
    /// <summary>Gets or sets the earliest start of the next request to the host.</summary>
    public DateTimeOffset NextAllowedAt { get; set; }

    /// <summary>Gets or sets the host's own permission: <c>open</c> or <c>granted</c> allow a fetch, any other value refuses it.</summary>
    public string Permission { get; set; } = "open";

    /// <summary>Gets or sets the permission of the nearest operator host policy, read like <see cref="Permission"/>.</summary>
    public string PolicyPermission { get; set; } = "open";

    /// <summary>Gets or sets the end of the wait a <c>Retry-After</c> asked for.</summary>
    public DateTimeOffset? RetryAfterUntil { get; set; }

    /// <summary>Gets or sets the end of the pause a refusal started.</summary>
    public DateTimeOffset? PausedUntil { get; set; }

    /// <summary>Gets or sets the <c>FetchOutcome</c> name that started the pause.</summary>
    public string? PauseReason { get; set; }

    /// <summary>Gets or sets the number of refusals in a row; each widens the next pause.</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>Gets or sets the host's own minimum gap between requests, in milliseconds.</summary>
    public int MinimumDelayMilliseconds { get; set; } = 2000;

    /// <summary>Gets or sets the <c>Crawl-delay</c> the host's robots ask for, in seconds.</summary>
    public int? CrawlDelaySeconds { get; set; }

    /// <summary>Gets or sets the gap a refusal raised above the minimum, in milliseconds.</summary>
    public int AdaptiveDelayMilliseconds { get; set; } = 2000;

    /// <summary>Gets or sets the cached <c>robots.txt</c> body.</summary>
    public string? RobotsBody { get; set; }

    /// <summary>Gets or sets the origin the cached robots were read from.</summary>
    public string? RobotsOrigin { get; set; }

    /// <summary>Gets or sets the HTTP status the robots request answered.</summary>
    public int? RobotsStatus { get; set; }

    /// <summary>Gets or sets when the robots were read.</summary>
    public DateTimeOffset? RobotsCachedAt { get; set; }
}

/// <summary>Holds a public response's validators and bounded body, never credentials.</summary>
/// <param name="ETag">The response's <c>ETag</c>.</param>
/// <param name="LastModified">The response's <c>Last-Modified</c>.</param>
/// <param name="Body">The decoded body a 304 replays.</param>
/// <param name="ContentType">The body's content type.</param>
public sealed record ResponseValidators(string? ETag, DateTimeOffset? LastModified, byte[]? Body = null, string? ContentType = null);
