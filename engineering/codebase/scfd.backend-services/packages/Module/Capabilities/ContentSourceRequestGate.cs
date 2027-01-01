using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;

/// <summary>Reuses the HTTP host repository for provider SDK calls without replacing their transport.</summary>
internal static class ContentSourceRequestGate
{
    internal static async Task<IContentSourceRequestLease> AcquireAsync(
        IFetchHostRepository hosts,
        string host,
        IUtcClock clock,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        TimeSpan? minimumDelay = null,
        bool queueAtHostPace = false)
    {
        var lease = await hosts.AcquireAsync(host, cancellationToken);

        try
        {
            var state = lease.State;

            var now = clock.UtcNow;
            var until = new[] { state.PausedUntil, state.RetryAfterUntil }.Max();

            if (until > now)
            {
                // The stored text is snake_case; a host row an older fetch handler wrote holds the member name.
                var outcome = SnakeCaseEnum<FetchOutcomeType>.ReadStored(state.PauseReason) is { } previous
                    && previous is not (FetchOutcomeType.Ok or FetchOutcomeType.Gone) ? previous : FetchOutcomeType.RateLimited;
                return new RequestLease(lease, clock, TimeSpan.Zero, outcome, until - now);
            }

            TimeSpan wait = state.NextAllowedAt - now;

            if (queueAtHostPace && wait > TimeSpan.Zero)
                return new RequestLease(lease, clock, TimeSpan.Zero, FetchOutcomeType.RateLimited, wait);

            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, timeProvider, cancellationToken);
            var gap = TimeSpan.FromMilliseconds(Math.Max(state.MinimumDelayMilliseconds, state.AdaptiveDelayMilliseconds));
            if (state.CrawlDelaySeconds is { } crawl && TimeSpan.FromSeconds(crawl) > gap)
                gap = TimeSpan.FromSeconds(crawl);
            if (minimumDelay is { } required && required > gap)
                gap = required;
            state.NextAllowedAt = clock.UtcNow + gap;
            await lease.SaveAsync(cancellationToken);

            return new RequestLease(lease, clock, gap, FetchOutcomeType.Ok, null);
        }
        catch
        {
            await lease.DisposeAsync();
            throw;
        }
    }

    private sealed class RequestLease(
        IFetchHostLease lease,
        IUtcClock clock,
        TimeSpan gap,
        FetchOutcomeType outcome,
        TimeSpan? retryAfter) : IContentSourceRequestLease, IStoreHostLease
    {
        /// <inheritdoc />
        public NpgsqlConnection? Connection => (lease as IStoreHostLease)?.Connection;
        /// <inheritdoc />
        public FetchOutcomeType OutcomeType { get; } = outcome;
        /// <inheritdoc />
        public TimeSpan? RetryAfter { get; } = retryAfter;

        /// <inheritdoc />
        public Task CompleteAsync(FetchOutcomeType result, CancellationToken cancellationToken = default)
        {
            return CompleteAsync(result, null, cancellationToken);
        }

        /// <inheritdoc />
        public async Task CompleteAsync(
            FetchOutcomeType result,
            TimeSpan? cooldown,
            CancellationToken cancellationToken)
        {
            if (OutcomeType != FetchOutcomeType.Ok)
                return;

            if (result is FetchOutcomeType.Ok or FetchOutcomeType.Gone)
            {
                lease.State.ConsecutiveFailures = 0;
                lease.State.PauseReason = null;
                lease.State.PauseChallengeType = null;
                lease.State.PausedUntil = null;
                lease.State.RetryAfterUntil = null;
            }
            var now = clock.UtcNow;
            if (cooldown is { } delay && delay > TimeSpan.Zero)
            {
                var until = now + delay;
                if (lease.State.RetryAfterUntil is null || lease.State.RetryAfterUntil < until)
                    lease.State.RetryAfterUntil = until;
                lease.State.PauseReason = SnakeCaseEnum<FetchOutcomeType>.ToText(FetchOutcomeType.RateLimited);
                lease.State.PauseChallengeType = null;
            }
            lease.State.NextAllowedAt = now + gap;
            await lease.SaveAsync(cancellationToken);
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            return lease.DisposeAsync();
        }
    }
}
