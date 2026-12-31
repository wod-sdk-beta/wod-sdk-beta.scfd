using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Records what a page's reply means: its outcome, the host's next wait or pause, and its validators.</summary>
internal sealed class HostReplyService(
    SourceFetchOptions options,
    IUtcClock clock,
    TimeProvider timeProvider)
{
    private readonly HostPacingPolicy _pacing = new(options, clock);

    /// <summary>Records a page's reply under the host's lock and names its outcome on the request.</summary>
    /// <param name="fetch">The fetch.</param>
    /// <param name="lease">The host's lock, held.</param>
    /// <param name="turn">The turn the request was sent at.</param>
    /// <param name="uri">The URL that replied.</param>
    /// <param name="response">The reply.</param>
    /// <param name="body">The decoded body, or the kept one a 304 stands for.</param>
    /// <param name="verdict">The check the reply stands for; null for a page.</param>
    internal async Task RecordAsync(
        RunningFetch fetch,
        IFetchHostLease lease,
        HostTurn turn,
        Uri uri,
        HttpResponseMessage response,
        byte[] body,
        ChallengeVerdict? verdict)
    {
        int status = (int)response.StatusCode;

        if (verdict is not null)
        {
            TimeSpan? backoff = verdict.RetryAfter;
            if (HostPauseRules.ShouldPauseHost(verdict.OutcomeType, status, backoff))
                backoff = _pacing.Pause(lease.State, verdict.OutcomeType, verdict.Type, backoff);
            else if (backoff is { } asked)
                _pacing.HoldBack(lease.State, asked, fetch.Counters);
            fetch.Request.Options.Set(SourceFetchMetadata.ResponseKey, new(verdict.OutcomeType, verdict.Type, backoff, verdict.Evidence));
            return;
        }

        var outcome = status is 404 or 410 ? FetchOutcomeType.Gone
            : status == 304 || response.IsSuccessStatusCode ? FetchOutcomeType.Ok : FetchOutcomeType.HttpError;
        var retryAfter = response.RetryAfter(clock.UtcNow);
        if (HostPauseRules.ShouldPauseHost(outcome, status, retryAfter))
        {
            retryAfter = _pacing.Pause(lease.State, outcome, null, retryAfter);
        }
        else
        {
            _pacing.Clear(lease.State, turn.Start, retryAfter);
            if (response.IsSuccessStatusCode && fetch.Request.Method == HttpMethod.Get && turn.IsSharedCache && fetch.Policy.ShouldCacheResponse)
                await SaveValidatorsAsync(lease, uri, response, body);
        }
        fetch.Request.Options.Set(SourceFetchMetadata.ResponseKey, new(outcome, RetryAfter: retryAfter));
    }

    /// <summary>Keeps a public page for the next conditional request, or forgets the one kept before.</summary>
    private async Task SaveValidatorsAsync(
        IFetchHostLease lease,
        Uri uri,
        HttpResponseMessage response,
        byte[] body)
    {
        bool cacheable = !SourceFetchMetadata.IsBodyPrefix(response)
            && response.Headers.CacheControl?.NoStore != true && response.Headers.CacheControl?.Private != true
            && !response.Headers.Vary.Any(value => !value.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase))
            && (response.Headers.ETag is not null || response.Content.Headers.LastModified is not null);
        using var bounded = new CancellationTokenSource(options.Timeout, timeProvider);
        await lease.SaveValidatorsAsync(uri.AbsoluteUri, cacheable
            ? new(response.Headers.ETag?.ToString(), response.Content.Headers.LastModified, body, response.Content.Headers.ContentType?.ToString())
            : new(null, null), bounded.Token);
    }
}
