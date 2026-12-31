using System.Net;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Applies the same durable politeness policy to typed fetches and a step's raw HTTP client.</summary>
/// <remarks>Described in <c>sources/Collection/README.md</c> § Fetching.</remarks>
internal sealed class SourceFetchHandler(
    IFetchTransportFactory transports,
    IFetchHostRepository hosts,
    SourceFetchOptions options,
    IChallengeDetector challenges,
    IUtcClock clock,
    TimeProvider timeProvider,
    CookieContainer? cookies = null,
    RouteRobotsCache? robotsByRoute = null) : HttpMessageHandler
{
    private readonly HostTurnService _turns = new(transports, hosts, options, challenges, clock, timeProvider, cookies, robotsByRoute ?? new());
    private readonly FetchRouteClient _client = new(options, challenges, clock);
    private readonly HostReplyService _replies = new(options, clock, timeProvider);
    private readonly HostPacingPolicy _pacing = new(options, clock);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var counters = new FetchResourceUsageCounters { ArrivedAt = clock.UtcNow, Caller = cancellationToken };
        request.Options.Set(FetchResourceUsageCounters.Key, counters);
        Uri? uri = request.RequestUri;

        if (!DestinationRules.IsWebUri(uri) || request.Method != HttpMethod.Get && request.Method != HttpMethod.Head)
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadRequest, FetchTexts.ReadUnsupported.ToText());

        var policy = request.Options.TryGetValue(SourceFetchMetadata.RequestKey, out var supplied)
            ? supplied
            : new FetchRequest { Uri = uri };

        if (policy.DestinationPolicy is not null && !policy.DestinationPolicy.IsAllowed(uri))
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.NotApproved, HttpStatusCode.BadRequest, FetchTexts.PageNotPermitted.ToText());

        // The deadline is kept here, not on the client, so a host that never answered is told from a caller's cancel.
        using var expiry = new CancellationTokenSource(options.Timeout, timeProvider);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, expiry.Token);
        var fetch = new RunningFetch { Request = request, Policy = policy, Host = uri.IdnHost.TrimEnd('.').ToLowerInvariant(), Counters = counters };

        try
        {
            return await SendWithinAsync(fetch, uri, deadline.Token);
        }
        catch (FetchTransportUnavailableException)
        {
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.CapabilityUnavailable, HttpStatusCode.ServiceUnavailable,
                FetchTexts.RouteUnavailable.ToText());
        }
        catch (HttpRequestException error) when (DestinationRules.IsBlocked(error))
        {
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadRequest, FetchTexts.AddressNotPublic.ToText());
        }
        catch (ResponseTooLargeException)
        {
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.ResponseTooLarge, HttpStatusCode.RequestEntityTooLarge,
                FetchTexts.BodyTooLarge.ToText());
        }
        catch (ResponseDecodeException)
        {
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.DecodeError, HttpStatusCode.BadGateway, FetchTexts.EncodingUnreadable.ToText());
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            return SyntheticResponseFactory.Create(request, FetchOutcomeType.NetworkError, HttpStatusCode.BadGateway, FetchTexts.ConnectionFailed.ToText(), counters.PausedFor);
        }
        catch (OperationCanceledException) when (expiry.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            if (counters.IsCommitted)
                throw;

            TimeSpan wait = counters.NextStartAt - clock.UtcNow ?? TimeSpan.Zero;
            return SyntheticResponseFactory.NotAsked(request, WaitRules.Longer(wait, options.MinimumDelay), FetchTexts.NotAsked.ToText());
        }
        finally
        {
            if (fetch.Route is not null)
                await fetch.Route.DisposeAsync();
        }
    }

    /// <summary>Sends the page and each redirect hop at its turn and records the reply under the host's lock.</summary>
    private async Task<HttpResponseMessage> SendWithinAsync(
        RunningFetch fetch,
        Uri uri,
        CancellationToken cancellationToken)
    {
        var (request, policy, counters) = (fetch.Request, fetch.Policy, fetch.Counters);
        // A redirect to the sign-in page is the site's answer, even when that page may not be read.
        ChallengeVerdict? signIn = null;

        for (int redirects = 0; ; redirects++)
        {
            var turn = await _turns.TakeAsync(fetch, uri, cancellationToken);

            if (turn.Refusal is { } refusal)
            {
                if (signIn is null || !request.Options.TryGetValue(SourceFetchMetadata.ResponseKey, out var said)
                    || said is not { OutcomeType: FetchOutcomeType.RobotsDisallowed, RetryAfter: null })
                    return refusal;

                var closing = await _turns.LockAsync(fetch.Host);

                try { return RefuseAtSignIn(request, closing.State, signIn); }
                finally { await HostTurnService.ReleaseAsync(closing); }
            }

            IFetchHostLease? lease = turn.Lease!;

            try
            {
                // Parallel fetches overlap in flight; an unpaced request keeps the host to itself until its reply.
                if (policy.Pace is not null)
                {
                    lease = null;
                    await HostTurnService.ReleaseAsync(turn.Lease!);
                }

                // From here the page is asked for: an end without its reply is a failure, not a wait.
                counters.IsCommitted = true;
                var route = fetch.Route!;
                using var message = _client.CreateMessage(uri, route, request.Method, request, turn.Validators);
                HttpResponseMessage response = await _client.SendAsync(message, uri, route, request.Method, FetchRouteClient.PrefixPolicy(request, uri),
                    counters, cancellationToken);

                // An unpaced request counts its gap from its reply.
                if (lease is not null)
                    lease.State.NextAllowedAt = WaitRules.Later(lease.State.NextAllowedAt, clock.UtcNow + turn.Gap);

                if (DestinationRules.ShouldFollowRedirect(response))
                {
                    Uri? next = DestinationRules.RedirectTarget(uri, response);

                    if (response.RetryAfter(clock.UtcNow) is { } asked)
                    {
                        lease ??= await _turns.LockAsync(fetch.Host);
                        _pacing.HoldBack(lease.State, asked, counters);
                    }

                    var landing = DestinationRules.IsSafeRedirect(uri, next) ? response.FindChallenge(challenges, request.RequestUri!, next, []) : null;
                    signIn = landing?.OutcomeType == FetchOutcomeType.LoginRequired ? landing : null;
                    response.Dispose();
                    if (redirects >= options.MaximumRedirects || !DestinationRules.IsSafeRedirect(uri, next) || !route.IsAllowed(next)
                        || policy.DestinationPolicy is not null && !policy.DestinationPolicy.IsAllowed(next))
                    {
                        if (signIn is null)
                            return SyntheticResponseFactory.Create(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadGateway,
                                FetchTexts.RedirectRefused.ToText());

                        lease ??= await _turns.LockAsync(fetch.Host);
                        return RefuseAtSignIn(request, lease.State, signIn);
                    }

                    uri = next;
                    continue;
                }

                byte[] body = await _client.ReadPageAsync(response, turn.Validators, cancellationToken);
                // A render follows the site's redirects itself, so where it ended is judged as a redirect's target is.
                Uri landed = message.Options.TryGetValue(SourceFetchMetadata.LandedKey, out var end) && DestinationRules.IsSafeRedirect(uri, end) ? end : uri;
                var verdict = response.FindChallenge(challenges, request.RequestUri!, landed, body);
                lease ??= await _turns.LockAsync(fetch.Host);
                await _replies.RecordAsync(fetch, lease, turn, uri, response, body, verdict);

                return response;
            }
            catch (Exception error) when (_pacing.FailureOf(error, counters) is { } failure)
            {
                // An unpaced request still holds the lock here, so nothing that waits for it goes out before the pause.
                lease ??= await _turns.LockAsync(fetch.Host);
                counters.PausedFor = _pacing.Pause(lease.State, failure, null, null);
                throw;
            }
            finally
            {
                if (lease is not null)
                    await HostTurnService.ReleaseAsync(lease);
            }
        }
    }

    /// <summary>Pauses the host for a sign-in page the fetch does not read, and answers with that wall.</summary>
    private HttpResponseMessage RefuseAtSignIn(
        HttpRequestMessage request,
        FetchHostState state,
        ChallengeVerdict wall)
    {
        TimeSpan wait = _pacing.Pause(state, wall.OutcomeType, wall.Type, wall.RetryAfter);

        return SyntheticResponseFactory.Create(request, wall.OutcomeType, HttpStatusCode.Forbidden, wall.Evidence, wait, wall.Type);
    }
}
