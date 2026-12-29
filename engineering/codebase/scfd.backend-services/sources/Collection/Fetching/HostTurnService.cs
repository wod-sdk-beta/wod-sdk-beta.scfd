using System.Net;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Takes a request's turn on its host, and takes and gives back the host's lock for its reply.</summary>
/// <remarks>Described in <c>sources/Collection/README.md</c> § Fetching.</remarks>
internal sealed class HostTurnService(
    IFetchTransportFactory transports,
    IFetchHostRepository hosts,
    SourceFetchOptions options,
    IChallengeDetector challenges,
    IUtcClock clock,
    TimeProvider timeProvider,
    CookieContainer? cookies,
    RouteRobotsCache robotsByRoute)
{
    private const string BudgetSpentMessage = "The request budget was spent before the page was read.";

    private readonly HostPacingPolicy pacing = new(options, clock);
    private readonly RobotsTxtService robots = new(options, challenges, clock, robotsByRoute);

    /// <summary>Waits for the request's turn under the model's rules, reading <c>robots.txt</c> first when it is due.</summary>
    /// <returns>The turn, with the host's lock still held, or the refusal that ends the fetch.</returns>
    internal async Task<HostTurn> TakeAsync(RunningFetch fetch, Uri uri, CancellationToken cancellationToken)
    {
        var (request, policy, counters) = (fetch.Request, fetch.Policy, fetch.Counters);
        string origin = uri.GetLeftPart(UriPartial.Authority);
        bool obeys = policy.RobotsPolicyType == RobotsPolicyType.Obey;
        DateTimeOffset? sleptFor = null;

        while (true)
        {
            TimeSpan wait;
            var lease = await hosts.AcquireAsync(fetch.Host, cancellationToken);
            bool isHeld = false;

            try
            {
                var state = lease.State;

                if (SyntheticResponseFactory.Paused(request, state, clock.UtcNow) is { } paused)
                    return new(paused);

                fetch.Route ??= await transports.AcquireAsync(uri, cookies, FetchRouteClient.PrefixPolicy(request, uri) is not null, cancellationToken);

                if (!fetch.Route.IsAllowed(uri))
                    return new(SyntheticResponseFactory.Create(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadRequest,
                        "Configured route does not allow the destination."));

                var kept = robots.AnswersFor(fetch, state);
                DateTimeOffset? robotsReadAt = null;

                while (true)
                {
                    var now = clock.UtcNow;
                    var answer = obeys && kept.ByOrigin.TryGetValue(origin, out var known) ? known : null;
                    var rules = answer is { RedirectsTo: null } ? RobotsRules.Parse(answer.Body ?? string.Empty, options.UserAgent) : null;
                    TimeSpan gap = pacing.Gap(state, policy, rules?.CrawlDelay);
                    Uri? robotsUrl = obeys ? robots.NextRead(origin, answer, gap, now) : null;

                    // A robots answer counts its gap, the delay it asked for included, from its reply.
                    if (robotsReadAt is { } read)
                        state.NextAllowedAt = WaitRules.Later(state.NextAllowedAt, read + gap);

                    if (obeys && robotsUrl is null && robots.Refuse(fetch, uri, state, answer!, rules!, kept.IsShared, gap, now) is { } closed)
                        return new(closed);

                    // Asked once a request is due, so a path the robots rules close is refused for them.
                    if (IsBudgetSpent(policy, counters))
                        return new(SyntheticResponseFactory.NotAsked(request, options.MinimumDelay, BudgetSpentMessage));

                    // The robots answer read just now may ask for a wait of its own.
                    DateTimeOffset start = WaitRules.Later(WaitRules.Later(state.NextAllowedAt, now), state.RetryAfterUntil ?? now);
                    counters.NextStartAt = start;

                    // Counted from the arrival, since the wait for the host's lock used the same deadline.
                    if (start - counters.ArrivedAt >= (counters.IsCommitted ? options.Timeout : options.MaximumStartWait))
                        return new(counters.IsCommitted && !counters.HasKeptRobots
                            ? SyntheticResponseFactory.Create(request, FetchOutcomeType.FetchTimeout, HttpStatusCode.RequestTimeout,
                                "The host's pace is too slow to finish this read in one fetch.")
                            : SyntheticResponseFactory.NotAsked(request, WaitRules.Longer(start - now, options.MinimumDelay),
                                SyntheticResponseFactory.NotAskedMessage));

                    // A request that slept until the next start takes it unless another request moved it meanwhile.
                    if (start > now && state.NextAllowedAt != sleptFor)
                    {
                        sleptFor = state.NextAllowedAt;
                        wait = start - now;
                        break;
                    }

                    // Saved before connecting, so a timed-out or interrupted request also leaves its gap.
                    state.NextAllowedAt = start + gap;
                    await lease.SaveAsync(cancellationToken);

                    if (robotsUrl is null)
                    {
                        var validators = kept.IsShared && policy.ShouldCacheResponse ? await lease.GetValidatorsAsync(uri.AbsoluteUri, cancellationToken) : null;
                        isHeld = true;
                        return new(null, lease, start, gap, validators, kept.IsShared);
                    }

                    counters.IsCommitted |= !kept.IsKept;
                    if (await robots.ReadAsync(fetch, robotsUrl, origin, answer, kept.ByOrigin, state, cancellationToken) is { } failure)
                        return new(failure);

                    counters.HasKeptRobots |= kept.IsKept;
                    robotsReadAt = clock.UtcNow;
                    sleptFor = null;
                }
            }
            catch (OperationCanceledException) when (counters.SentAt is not null && !counters.Caller.IsCancellationRequested)
            {
                // robots.txt was asked for and got no reply: the read failed, as one whose page gets none.
                counters.PausedFor = pacing.IsHostSilent(counters) ? pacing.Pause(lease.State, FetchOutcomeType.FetchTimeout, null, null) : null;
                return new(SyntheticResponseFactory.Create(request, FetchOutcomeType.FetchTimeout, HttpStatusCode.RequestTimeout,
                    "The host's robots.txt did not answer.", counters.PausedFor));
            }
            catch (Exception error) when (pacing.FailureOf(error, counters) is { } failure)
            {
                counters.PausedFor = pacing.Pause(lease.State, failure, null, null);
                throw;
            }
            finally
            {
                if (!isHeld)
                    await ReleaseAsync(lease);
            }

            await Task.Delay(wait, timeProvider, cancellationToken);
        }
    }

    /// <summary>Takes the host's lock for a record, however the fetch's own deadline stands.</summary>
    internal async Task<IFetchHostLease> LockAsync(string host)
    {
        using var bounded = new CancellationTokenSource(options.Timeout, timeProvider);

        return await hosts.AcquireAsync(host, bounded.Token);
    }

    /// <summary>Saves the host's state and gives its lock back, also when the save fails.</summary>
    internal static async Task ReleaseAsync(IFetchHostLease lease)
    {
        try
        {
            // Persist a taken turn or a recorded reply even if cancellation arrived meanwhile.
            await lease.SaveAsync(CancellationToken.None);
        }
        finally
        {
            await lease.DisposeAsync();
        }
    }

    /// <summary>Tells whether the fetch sent every request it may, so the next one is left to another fetch.</summary>
    private static bool IsBudgetSpent(FetchRequest policy, FetchResourceUsageCounters counters) => counters.Requests >= policy.MaxRequests;
}
