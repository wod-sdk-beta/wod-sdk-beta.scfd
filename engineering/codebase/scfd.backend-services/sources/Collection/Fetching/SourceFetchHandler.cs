using System.Net;
using System.Net.Http.Headers;
using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Http.Safety;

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
    private const int ChallengeBodyBytes = 65536;
    private RouteRobotsCache RouteRobots { get; } = robotsByRoute ?? new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var fetch = new FetchResourceUsageCounters { ArrivedAt = clock.UtcNow, Caller = cancellationToken };
        request.Options.Set(FetchResourceUsageCounters.Key, fetch);
        Uri? uri = request.RequestUri;

        if (!IsWebUri(uri) || request.Method != HttpMethod.Get && request.Method != HttpMethod.Head)
            return Synthetic(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadRequest, "Only absolute HTTP(S) page reads are supported.");

        var policy = request.Options.TryGetValue(SourceFetchMetadata.RequestKey, out var supplied)
            ? supplied
            : new FetchRequest { Uri = uri! };

        if (policy.DestinationPolicy is not null && !policy.DestinationPolicy.IsAllowed(uri!))
            return Synthetic(request, FetchOutcomeType.NotApproved, HttpStatusCode.BadRequest, "The source does not permit this page route.");

        // The deadline is kept here, not on the client, so a host that never answered is told from a caller's cancel.
        using var expiry = new CancellationTokenSource(options.Timeout, timeProvider);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, expiry.Token);
        string host = uri!.IdnHost.TrimEnd('.').ToLowerInvariant();
        var held = new HeldRoute();

        try
        {
            return await SendWithinAsync(request, policy, uri, host, held, fetch, deadline.Token);
        }
        catch (FetchTransportUnavailableException)
        {
            return Synthetic(request, FetchOutcomeType.CapabilityUnavailable, HttpStatusCode.ServiceUnavailable,
                "The configured route or session is unavailable. Check its provider settings.");
        }
        catch (HttpRequestException error) when (IsBlockedDestination(error))
        {
            return Synthetic(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadRequest, "Destination failed the public-network policy.");
        }
        catch (ResponseTooLargeException)
        {
            return Synthetic(request, FetchOutcomeType.ResponseTooLarge, HttpStatusCode.RequestEntityTooLarge, "Response exceeded the configured byte limit.");
        }
        catch (ResponseDecodeException)
        {
            return Synthetic(request, FetchOutcomeType.DecodeError, HttpStatusCode.BadGateway, DecodeMessage);
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            return Synthetic(request, FetchOutcomeType.NetworkError, HttpStatusCode.BadGateway, "Direct connection failed.", fetch.PausedFor);
        }
        catch (OperationCanceledException) when (expiry.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            if (fetch.IsCommitted)
                throw;

            TimeSpan wait = fetch.NextStartAt - clock.UtcNow ?? TimeSpan.Zero;
            return NotAsked(request, wait > options.MinimumDelay ? wait : options.MinimumDelay);
        }
        finally
        {
            if (held.Route is not null)
                await held.Route.DisposeAsync();
        }
    }

    /// <summary>Sends the page and each redirect hop at its turn and records the reply under the host's lock.</summary>
    private async Task<HttpResponseMessage> SendWithinAsync(HttpRequestMessage request, FetchRequest policy, Uri uri, string host, HeldRoute held,
        FetchResourceUsageCounters fetch, CancellationToken cancellationToken)
    {
        // A redirect to the sign-in page is the site's answer, even when that page may not be read.
        ChallengeVerdict? signIn = null;

        for (int redirects = 0; ; redirects++)
        {
            var turn = await TakeTurnAsync(request, policy, uri, host, held, fetch, cancellationToken);

            if (turn.Refusal is { } refusal)
            {
                if (signIn is null || !request.Options.TryGetValue(SourceFetchMetadata.ResponseKey, out var said)
                    || said is not { OutcomeType: FetchOutcomeType.RobotsDisallowed, RetryAfter: null })
                    return refusal;

                var closing = await LockAsync(host);
                try { return RefuseAtSignIn(request, closing.State, signIn); }
                finally { await ReleaseAsync(closing); }
            }

            IFetchHostLease? lease = turn.Lease!;

            try
            {
                // Parallel fetches overlap in flight; an unpaced request keeps the host to itself until its reply.
                if (policy.Pace is not null)
                    lease = await ReleaseAsync(lease);

                // From here the page is asked for: an end without its reply is a failure, not a wait.
                fetch.IsCommitted = true;
                var route = held.Route!;
                using var message = CreateMessage(uri, route, request.Method, request, turn.Validators);
                HttpResponseMessage response = await SendAndReadAsync(message, uri, route, request.Method, PrefixPolicy(request, uri), fetch, cancellationToken);
                int status = (int)response.StatusCode;

                // An unpaced request counts its gap from its reply.
                if (lease is not null)
                    lease.State.NextAllowedAt = Later(lease.State.NextAllowedAt, clock.UtcNow + turn.Gap);

                if (ShouldFollowRedirect(response))
                {
                    Uri? location = response.Headers.Location;
                    Uri? next = location is not null && Uri.TryCreate(uri, location, out var resolved) ? resolved : null;

                    if (RetryAfter(response) is { } asked)
                    {
                        lease ??= await LockAsync(host);
                        HoldBack(lease.State, asked, fetch);
                    }

                    var landing = IsSafeRedirect(uri, next) ? Detect(request.RequestUri!, next!, response, []) : null;
                    signIn = landing?.OutcomeType == FetchOutcomeType.LoginRequired ? landing : null;
                    response.Dispose();
                    if (redirects >= options.MaximumRedirects || !IsSafeRedirect(uri, next) || !route.IsAllowed(next!)
                        || policy.DestinationPolicy is not null && !policy.DestinationPolicy.IsAllowed(next!))
                    {
                        if (signIn is null)
                            return Synthetic(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadGateway, "Redirect left the source host or violated its transport policy.");

                        lease ??= await LockAsync(host);
                        return RefuseAtSignIn(request, lease.State, signIn);
                    }

                    uri = next!;
                    continue;
                }

                byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                if (status == 304 && turn.Validators?.Body is { } cachedBody)
                {
                    if (cachedBody.Length > options.MaximumResponseBytes)
                    {
                        response.Dispose();
                        throw new ResponseTooLargeException();
                    }

                    response.Content.Dispose();
                    response.Content = new ByteArrayContent(cachedBody);
                    if (MediaTypeHeaderValue.TryParse(turn.Validators.ContentType, out var contentType))
                        response.Content.Headers.ContentType = contentType;
                    body = cachedBody;
                }
                // A render follows the site's redirects itself, so where it ended is judged as a redirect's target is.
                Uri landed = message.Options.TryGetValue(SourceFetchMetadata.LandedKey, out var end) && IsSafeRedirect(uri, end) ? end : uri;
                var verdict = Detect(request.RequestUri!, landed, response, body);
                lease ??= await LockAsync(host);

                if (verdict is not null)
                {
                    TimeSpan? backoff = verdict.RetryAfter;
                    if (HostPauseRules.ShouldPauseHost(verdict.OutcomeType, status, backoff))
                        backoff = Pause(lease.State, verdict.OutcomeType, verdict.Type, backoff);
                    else if (backoff is { } asked)
                        HoldBack(lease.State, asked, fetch);
                    request.Options.Set(SourceFetchMetadata.ResponseKey, new(verdict.OutcomeType, verdict.Type, backoff, verdict.Evidence));
                    return response;
                }

                var outcome = status is 404 or 410 ? FetchOutcomeType.Gone
                    : status == 304 || response.IsSuccessStatusCode ? FetchOutcomeType.Ok : FetchOutcomeType.HttpError;
                var retryAfter = RetryAfter(response);
                if (HostPauseRules.ShouldPauseHost(outcome, status, retryAfter))
                    retryAfter = Pause(lease.State, outcome, null, retryAfter);
                else
                    await RecordReplyAsync(lease, uri, request.Method, policy, response, body, retryAfter, turn);
                request.Options.Set(SourceFetchMetadata.ResponseKey, new(outcome, RetryAfter: retryAfter));
                return response;
            }
            catch (Exception error) when (FailureOf(error, fetch) is { } failure)
            {
                // An unpaced request still holds the lock here, so nothing that waits for it goes out before the pause.
                lease ??= await LockAsync(host);
                fetch.PausedFor = Pause(lease.State, failure, null, null);
                throw;
            }
            finally
            {
                if (lease is not null)
                    await ReleaseAsync(lease);
            }
        }
    }

    /// <summary>Pauses the host for a sign-in page the fetch does not read, and answers with that wall.</summary>
    private HttpResponseMessage RefuseAtSignIn(HttpRequestMessage request, FetchHostState state, ChallengeVerdict wall)
    {
        TimeSpan wait = Pause(state, wall.OutcomeType, wall.Type, wall.RetryAfter);

        return Synthetic(request, wall.OutcomeType, HttpStatusCode.Forbidden, wall.Evidence, wait, wall.Type);
    }

    /// <summary>Waits for the request's turn under the model's rules, reading <c>robots.txt</c> first when it is due.</summary>
    /// <returns>The turn, with the host's lock still held, or the refusal that ends the fetch.</returns>
    private async Task<Turn> TakeTurnAsync(HttpRequestMessage request, FetchRequest policy, Uri uri, string host, HeldRoute held,
        FetchResourceUsageCounters fetch, CancellationToken cancellationToken)
    {
        string origin = uri.GetLeftPart(UriPartial.Authority);
        bool obeys = policy.RobotsPolicyType == RobotsPolicyType.Obey;
        DateTimeOffset? sleptFor = null;

        while (true)
        {
            TimeSpan wait;
            var lease = await hosts.AcquireAsync(host, cancellationToken);
            bool isHeld = false;

            try
            {
                var state = lease.State;

                if (PausedResponse(request, state, clock.UtcNow) is { } paused)
                    return new(paused);

                held.Route ??= await transports.AcquireAsync(uri, cookies, PrefixPolicy(request, uri) is not null, cancellationToken);
                var route = held.Route;

                if (!route.IsAllowed(uri))
                    return new(Synthetic(request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadRequest, "Configured route does not allow the destination."));

                bool isAnonymous = route.Cookies is null && !request.Headers.Contains("Authorization") && !request.Headers.Contains("Cookie");
                bool isSharedCache = !route.IsPrivate && isAnonymous;
                bool isKept = isSharedCache || route.IsRobotsCachedByRoute && isAnonymous;
                var robots = isSharedCache ? state.Robots : isKept ? RouteRobots.For(host, route.RouteKey) : held.Robots;
                DateTimeOffset? robotsReadAt = null;

                while (true)
                {
                    var now = clock.UtcNow;
                    var answer = obeys && robots.TryGetValue(origin, out var known) ? known : null;
                    var rules = answer is { RedirectsTo: null } ? RobotsRules.Parse(answer.Body ?? string.Empty, options.UserAgent) : null;
                    TimeSpan gap = Gap(state, policy, rules?.CrawlDelay);
                    Uri? robotsUrl = !obeys ? null
                        : answer is null || answer.CachedAt + RobotsLifetime(answer, gap) <= now ? new Uri(origin + "/robots.txt")
                        : answer.RedirectsTo;

                    // A robots answer counts its gap, the delay it asked for included, from its reply.
                    if (robotsReadAt is { } read)
                        state.NextAllowedAt = Later(state.NextAllowedAt, read + gap);

                    if (obeys && robotsUrl is null)
                    {
                        if (answer!.Status >= 500)
                        {
                            TimeSpan asked = state.RetryAfterUntil - now ?? TimeSpan.Zero;
                            TimeSpan delay = Pause(state, FetchOutcomeType.HttpError, null, Longer(TimeSpan.FromMinutes(5), asked));
                            return new(Synthetic(request, FetchOutcomeType.HttpError, HttpStatusCode.ServiceUnavailable, "Robots policy is temporarily unavailable.", delay));
                        }

                        if (isSharedCache)
                            state.CrawlDelaySeconds = rules!.CrawlDelay is { } crawlDelay ? (int)Math.Ceiling(crawlDelay.TotalSeconds) : null;
                        if (!rules!.IsAllowed(uri))
                        {
                            // A robots.txt that is itself refused closes the whole host, so the refusal names the wait; a rule names none.
                            TimeSpan? closed = answer.Status is 401 or 403
                                ? Longer(answer.CachedAt + RobotsLifetime(answer, gap) - now, state.PausedUntil - now ?? TimeSpan.Zero) : null;
                            return new(Synthetic(request, FetchOutcomeType.RobotsDisallowed, HttpStatusCode.Forbidden, "Host robots policy disallows this path.", closed));
                        }
                    }

                    // The robots answer read just now may ask for a wait of its own.
                    DateTimeOffset start = Later(Later(state.NextAllowedAt, now), state.RetryAfterUntil ?? now);
                    fetch.NextStartAt = start;

                    // Counted from the arrival, since the wait for the host's lock used the same deadline.
                    if (start - fetch.ArrivedAt >= (fetch.IsCommitted ? options.Timeout : options.MaximumStartWait))
                        return new(fetch.IsCommitted && !fetch.HasKeptRobots
                            ? Synthetic(request, FetchOutcomeType.FetchTimeout, HttpStatusCode.RequestTimeout, "The host's pace is too slow to finish this read in one fetch.")
                            : NotAsked(request, start - now));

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
                        var validators = isSharedCache && policy.ShouldCacheResponse ? await lease.GetValidatorsAsync(uri.AbsoluteUri, cancellationToken) : null;
                        isHeld = true;
                        return new(null, lease, start, gap, validators, isSharedCache);
                    }

                    fetch.IsCommitted |= !isKept;
                    if (await ReadRobotsAsync(request, robotsUrl, origin, answer, robots, route, state, fetch, cancellationToken) is { } failure)
                        return new(failure);

                    fetch.HasKeptRobots |= isKept;
                    robotsReadAt = clock.UtcNow;
                    sleptFor = null;
                }
            }
            catch (OperationCanceledException) when (fetch.SentAt is not null && !fetch.Caller.IsCancellationRequested)
            {
                // robots.txt was asked for and got no reply: the read failed, as one whose page gets none.
                fetch.PausedFor = IsHostSilent(fetch) ? Pause(lease.State, FetchOutcomeType.FetchTimeout, null, null) : null;
                return new(Synthetic(request, FetchOutcomeType.FetchTimeout, HttpStatusCode.RequestTimeout, "The host's robots.txt did not answer.", fetch.PausedFor));
            }
            catch (Exception error) when (FailureOf(error, fetch) is { } failure)
            {
                fetch.PausedFor = Pause(lease.State, failure, null, null);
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

    /// <summary>Sends one robots request and keeps its answer, or the redirect the next turn follows.</summary>
    /// <returns>The refusal that ends the fetch, or null when the answer was kept.</returns>
    private async Task<HttpResponseMessage?> ReadRobotsAsync(HttpRequestMessage original, Uri target, string origin, RobotsAnswer? followed,
        IDictionary<string, RobotsAnswer> robots, IFetchTransportLease route, FetchHostState state, FetchResourceUsageCounters fetch,
        CancellationToken cancellationToken)
    {
        if (!route.IsAllowed(target))
            throw new FetchTransportUnavailableException("The configured route does not allow this origin.");

        int redirects = followed?.RedirectsTo == target ? followed.Redirects : 0;
        using var message = CreateMessage(target, route, HttpMethod.Get, null, null);
        message.Options.Set(SourceFetchMetadata.RobotsKey, true);
        using var response = await SendAndReadAsync(message, target, route, HttpMethod.Get, null, fetch, cancellationToken);
        int status = (int)response.StatusCode;
        TimeSpan? retryAfter = RetryAfter(response);

        // Whatever robots.txt answers, the wait it asks for holds back the next request.
        if (retryAfter is { } asked)
            HoldBack(state, asked, fetch);

        if (ShouldFollowRedirect(response))
        {
            Uri? location = response.Headers.Location;
            Uri? next = location is not null && Uri.TryCreate(target, location, out var resolved) ? resolved : null;

            if (redirects >= options.MaximumRedirects || !IsSafeRedirect(target, next) || !route.IsAllowed(next!))
            {
                robots.Remove(origin);
                return Synthetic(original, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadGateway, "Robots redirect left the source host.");
            }

            robots[origin] = new(status, null, clock.UtcNow, next, redirects + 1);
            return null;
        }

        byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var verdict = Detect(target, target, response, body);

        // A bare 401 or 403 is robots' own refusal of every path, judged below; a gate is about a page, not about rules.
        if (verdict is not null && HostPauseRules.ShouldPauseHost(verdict.OutcomeType, status, verdict.RetryAfter)
            && (verdict.OutcomeType != FetchOutcomeType.Blocked || status is not (401 or 403)))
        {
            TimeSpan wait = Pause(state, verdict.OutcomeType, verdict.Type, verdict.RetryAfter);
            return Synthetic(original, verdict.OutcomeType, response.StatusCode, "Robots request was refused.", wait, verdict.Type);
        }

        robots[origin] = new(status, status is 401 or 403 ? "User-agent: *\nDisallow: /"
            : status is >= 400 and < 500 ? string.Empty : Decode(body, response.Content.Headers.ContentType?.CharSet), clock.UtcNow, null, redirects);
        if (status is 401 or 403)
            Pause(state, FetchOutcomeType.RobotsDisallowed, null, retryAfter);

        return null;
    }

    /// <summary>Gets how long a robots answer is kept: an error or a refusal briefly, rules for the cache time.</summary>
    private TimeSpan RobotsLifetime(RobotsAnswer answer, TimeSpan gap) => answer.Status >= 500 ? TimeSpan.FromMinutes(5)
        : answer.Status is 401 or 403 ? options.RefusalBackoff
        // A delay as long as the cache would give every start to robots.txt and none to a page.
        : options.RobotsCacheDuration + gap;

    /// <summary>Gets the gap a request leaves behind its start: the largest its host, robots or a refusal ask for.</summary>
    private TimeSpan Gap(FetchHostState state, FetchRequest policy, TimeSpan? crawlDelay)
    {
        TimeSpan adaptive = TimeSpan.FromMilliseconds(state.AdaptiveDelayMilliseconds);
        TimeSpan gap = Longer(TimeSpan.FromSeconds(state.CrawlDelaySeconds ?? 0), crawlDelay ?? TimeSpan.Zero);

        // The pipeline's own gap replaces the host's pace; a host, robots or refusal delay still binds.
        if (policy.Pace?.Gap is { } own)
            return Longer(gap, adaptive > options.MinimumDelay && adaptive > own ? adaptive : own);

        gap = Longer(gap, Longer(options.MinimumDelay, TimeSpan.FromMilliseconds(state.MinimumDelayMilliseconds)));
        return Longer(gap, Longer(policy.MinDelay ?? TimeSpan.Zero, adaptive));
    }

    /// <summary>Answers a request the host's pause stops with the outcome that set it; null when open.</summary>
    private static HttpResponseMessage? PausedResponse(HttpRequestMessage request, FetchHostState state, DateTimeOffset now)
    {
        var pausedUntil = Later(state.PausedUntil, state.RetryAfterUntil);

        if (pausedUntil is not { } until || until <= now)
            return null;

        var outcome = PauseOutcome(state.PauseReason);
        if (outcome == FetchOutcomeType.FetchTimeout)
            return NotAsked(request, until - now);

        return Synthetic(request, outcome, outcome == FetchOutcomeType.RateLimited ? HttpStatusCode.TooManyRequests : HttpStatusCode.Forbidden,
            "Host remains paused after its previous response.", until - now, PauseChallenge(outcome, state.PauseChallengeType));
    }

    /// <summary>Answers a fetch whose page was not asked for with the wait until it may be.</summary>
    /// <remarks>Described in <c>sources/Collection/README.md</c> § Fetching.</remarks>
    private static HttpResponseMessage NotAsked(HttpRequestMessage request, TimeSpan wait)
    {
        var response = Synthetic(request, FetchOutcomeType.FetchTimeout, HttpStatusCode.RequestTimeout, NotAskedMessage, wait);
        request.Options.Set(SourceFetchMetadata.ResponseKey, new(FetchOutcomeType.FetchTimeout, RetryAfter: wait, Message: NotAskedMessage, IsDeferred: true));

        return response;
    }

    /// <summary>Takes the host's lock for a record, however the fetch's own deadline stands.</summary>
    private async Task<IFetchHostLease> LockAsync(string host)
    {
        using var bounded = new CancellationTokenSource(options.Timeout, timeProvider);

        return await hosts.AcquireAsync(host, bounded.Token);
    }

    /// <summary>Saves the host's state and gives its lock back.</summary>
    /// <returns>Null, for the variable that held the lease.</returns>
    private static async Task<IFetchHostLease?> ReleaseAsync(IFetchHostLease lease)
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

        return null;
    }

    /// <summary>Names the outcome a failed request pauses its host with; null when the host is not at fault.</summary>
    private FetchOutcomeType? FailureOf(Exception error, FetchResourceUsageCounters fetch) => error switch
    {
        ResponseTooLargeException => FetchOutcomeType.ResponseTooLarge,
        HttpRequestException when IsBlockedDestination(error) => null,
        HttpRequestException or IOException => FetchOutcomeType.NetworkError,
        // A silent host pauses as a failed connection does; a caller that gave up says nothing about it.
        OperationCanceledException when IsHostSilent(fetch) && !fetch.Caller.IsCancellationRequested => FetchOutcomeType.FetchTimeout,
        _ => null,
    };

    /// <summary>Holds the host's next request back for the wait a reply names; a long one is a pause.</summary>
    private void HoldBack(FetchHostState state, TimeSpan wait, FetchResourceUsageCounters fetch)
    {
        DateTimeOffset until = clock.UtcNow + wait;

        if (until - fetch.ArrivedAt < options.Timeout)
            state.NextAllowedAt = Later(state.NextAllowedAt, until);
        else
            state.RetryAfterUntil = Later(state.RetryAfterUntil, until);
    }

    /// <summary>Records a read reply in the host's state; it never moves the next allowed time.</summary>
    private async Task RecordReplyAsync(IFetchHostLease lease, Uri uri, HttpMethod method, FetchRequest policy, HttpResponseMessage response,
        byte[] body, TimeSpan? retryAfter, Turn turn)
    {
        var state = lease.State;
        var now = clock.UtcNow;

        // A pause that began after the request's start is a sibling's refusal, which a reply in flight never lifts.
        if (state.PausedUntil is not { } paused || paused <= turn.Start)
        {
            state.ConsecutiveFailures = 0;
            state.PauseReason = null;
            state.PauseChallengeType = null;
            state.PausedUntil = null;
        }
        DateTimeOffset? stated = retryAfter is { } wait ? now + wait : null;
        state.RetryAfterUntil = state.RetryAfterUntil is { } siblings && siblings > turn.Start ? Later(siblings, stated) : stated;
        state.AdaptiveDelayMilliseconds = Math.Max((int)options.MinimumDelay.TotalMilliseconds, (int)(state.AdaptiveDelayMilliseconds * 0.9));

        if (!response.IsSuccessStatusCode || method != HttpMethod.Get || !turn.IsSharedCache || !policy.ShouldCacheResponse)
            return;

        bool cacheable = !SourceFetchMetadata.IsBodyPrefix(response)
            && response.Headers.CacheControl?.NoStore != true && response.Headers.CacheControl?.Private != true
            && !response.Headers.Vary.Any(value => !value.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase))
            && (response.Headers.ETag is not null || response.Content.Headers.LastModified is not null);
        using var bounded = new CancellationTokenSource(options.Timeout, timeProvider);
        await lease.SaveValidatorsAsync(uri.AbsoluteUri, cacheable
            ? new(response.Headers.ETag?.ToString(), response.Content.Headers.LastModified, body, response.Content.Headers.ContentType?.ToString())
            : new(null, null), bounded.Token);
    }

    /// <summary>Holds a fetch's route, so it is released however the fetch ends, and the robots no cache keeps.</summary>
    private sealed class HeldRoute
    {
        internal IFetchTransportLease? Route { get; set; }
        internal IDictionary<string, RobotsAnswer> Robots { get; } = new Dictionary<string, RobotsAnswer>(StringComparer.Ordinal);
    }

    /// <summary>Represents a request's turn with the host's lock held, or the refusal that ends the fetch.</summary>
    private sealed record Turn(HttpResponseMessage? Refusal, IFetchHostLease? Lease, DateTimeOffset Start, TimeSpan Gap,
        ResponseValidators? Validators, bool IsSharedCache)
    {
        internal Turn(HttpResponseMessage refusal) : this(refusal, null, default, default, null, false)
        {
        }
    }

    /// <summary>Tells whether a request waited half the deadline for its reply; less is our own wait's doing.</summary>
    private bool IsHostSilent(FetchResourceUsageCounters resourceUsage) =>
        resourceUsage.SentAt is { } sent && clock.GetElapsedTime(sent) >= options.Timeout / 2;

    private HttpRequestMessage CreateMessage(Uri uri, IFetchTransportLease route, HttpMethod method, HttpRequestMessage? original,
        ResponseValidators? validators)
    {
        var message = new HttpRequestMessage(method, uri) { Version = HttpVersion.Version11, VersionPolicy = HttpVersionPolicy.RequestVersionOrLower };
        if (original is not null)
        {
            foreach (var header in original.Headers)
                if (!header.Key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase)
                    && !header.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
                    && !header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase))
                    message.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        message.Headers.UserAgent.ParseAdd(options.UserAgent);
        message.Headers.AcceptEncoding.Clear();
        foreach (string encoding in ContentDecoder.Requested)
            message.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));
        if (validators?.ETag is { } etag && !message.Headers.Contains("If-None-Match"))
            message.Headers.TryAddWithoutValidation("If-None-Match", etag);
        if (validators?.LastModified is { } modified && message.Headers.IfModifiedSince is null)
            message.Headers.IfModifiedSince = modified;
        if (route.Cookies?.GetCookieHeader(uri) is { Length: > 0 } cookieHeader)
            message.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

        return message;
    }

    private static IFetchHtmlPrefixPolicy? PrefixPolicy(HttpRequestMessage? request, Uri uri) =>
        request?.Method == HttpMethod.Get && request.Options.TryGetValue(SourceFetchMetadata.RequestKey, out var policy)
        && policy.HtmlPrefixPolicy is { } prefix && prefix.IsPrefixAllowed(uri) ? prefix : null;

    private async Task<HttpResponseMessage> SendAndReadAsync(HttpRequestMessage message, Uri uri, IFetchTransportLease route, HttpMethod method,
        IFetchHtmlPrefixPolicy? prefixPolicy, FetchResourceUsageCounters resourceUsage, CancellationToken cancellationToken)
    {
        resourceUsage.Requests++;
        resourceUsage.SentAt = clock.GetTimestamp();
        HttpResponseMessage response = await route.Client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        try
        {
            if (route.Cookies is { } sessionCookies && response.Headers.TryGetValues("Set-Cookie", out var setCookies))
                foreach (string value in setCookies)
                {
                    try { sessionCookies.SetCookies(uri, value); }
                    catch (CookieException) { /* A malformed anonymous cookie cannot make a page unreadable. */ }
                }

            if (method != HttpMethod.Head && response.Content.Headers.ContentLength > options.MaximumResponseBytes)
                throw new ResponseTooLargeException();

            MediaTypeHeaderValue? contentType = response.Content.Headers.ContentType;
            string? charset = contentType?.CharSet?.Trim('"');
            IFetchHtmlPrefixPolicy? htmlPrefix = route.CanStopBodyEarly && response.StatusCode == HttpStatusCode.OK
                && string.Equals(contentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase)
                && (charset is null || charset.Equals("utf-8", StringComparison.OrdinalIgnoreCase)) ? prefixPolicy : null;

            using var buffer = new MemoryStream();
            await using var wire = new MeteredStream(await response.Content.ReadAsStreamAsync(cancellationToken), resourceUsage);
            // A reply without a body (HEAD, 204, 205, 304) can name an encoding it does not use.
            bool hasBody = method != HttpMethod.Head
                && response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.ResetContent or HttpStatusCode.NotModified);
            ContentDecoder? decoder = null;

            if (hasBody && !ContentDecoder.TryOpen(response.Content.Headers, wire, out decoder))
                throw new ResponseDecodeException();

            Stream source = decoder?.Stream ?? wire;
            byte[] chunk = new byte[8192];
            bool stoppedEarly = false;

            try
            {
                while (true)
                {
                    int read;

                    try
                    {
                        read = await source.ReadAsync(chunk, cancellationToken);
                    }
                    catch (Exception error) when (decoder is not null && (error is InvalidDataException
                        || error is InvalidOperationException and not ObjectDisposedException))
                    {
                        throw new ResponseDecodeException();
                    }

                    if (read == 0)
                        break;
                    // The limit is on decoded bytes, so a small body that inflates past it stops here.
                    if (buffer.Length + read > options.MaximumResponseBytes)
                        throw new ResponseTooLargeException();

                    int previousLength = (int)buffer.Length;
                    buffer.Write(chunk, 0, read);

                    // Keep the full challenge probe available unless the declared wire length has arrived.
                    if (htmlPrefix is not null && buffer.Length >= ChallengeBodyBytes
                        && (response.Content.Headers.ContentLength is not { } wireLength || wire.Total < wireLength)
                        && htmlPrefix.ShouldStopReading(uri, buffer.GetBuffer().AsSpan(0, (int)buffer.Length),
                            previousLength < ChallengeBodyBytes ? 0 : previousLength))
                    {
                        stoppedEarly = true;
                        break;
                    }
                }
                if (decoder is not null && !stoppedEarly)
                {
                    await DrainAsync(wire, chunk, cancellationToken);

                    if (!decoder.IsComplete(buffer.Length))
                        throw new ResponseDecodeException();
                }
            }
            finally
            {
                if (decoder is not null)
                    await decoder.DisposeAsync();
            }

            var content = new ByteArrayContent(buffer.ToArray());
            foreach (var header in response.Content.Headers)
                if (decoder is null && !stoppedEarly || !header.Key.Equals("Content-Encoding", StringComparison.OrdinalIgnoreCase)
                    && !header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            response.Content.Dispose();
            response.Content = content;
            response.RequestMessage = message;
            if (stoppedEarly)
                message.Options.Set(SourceFetchMetadata.BodyPrefixKey, true);
            resourceUsage.SentAt = null;

            return response;
        }
        // A refusal and a server error's wait are told by status and headers, so a body that cannot be read hides neither.
        catch (Exception error) when (error is ResponseDecodeException or ResponseTooLargeException or IOException or HttpRequestException
            && (Detect(uri, uri, response, []) is not null || (int)response.StatusCode >= 500 && RetryAfter(response) is not null))
        {
            response.Content.Dispose();
            response.Content = new ByteArrayContent([]);
            response.RequestMessage = message;
            resourceUsage.SentAt = null;

            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    /// <summary>Reads what a decoder left on the wire, so every wire byte is metered.</summary>
    private async Task DrainAsync(MeteredStream wire, byte[] sink, CancellationToken cancellationToken)
    {
        long drained = 0;
        while (drained <= options.MaximumResponseBytes)
        {
            int read = await wire.ReadAsync(sink, cancellationToken);

            if (read == 0)
                break;

            drained += read;
        }
    }

    private ChallengeVerdict? Detect(Uri asked, Uri uri, HttpResponseMessage response, byte[] body) => challenges.Detect(new ChallengeProbe
    {
        RequestUri = asked,
        FinalUri = uri,
        StatusCode = (int)response.StatusCode,
        ContentType = response.Content.Headers.ContentType?.MediaType,
        Headers = Headers(response),
        Body = Decode(body.AsSpan(0, Math.Min(body.Length, ChallengeBodyBytes)).ToArray(), response.Content.Headers.ContentType?.CharSet)
    });

    private TimeSpan Pause(FetchHostState state, FetchOutcomeType outcome, ChallengeType? challenge, TimeSpan? retryAfter)
    {
        TimeSpan delay = HostPauseRules.PauseFor(state.ConsecutiveFailures++, options.RefusalBackoff, HostPauseRules.MaximumPause, retryAfter);
        DateTimeOffset until = clock.UtcNow + delay;
        // The reason belongs to the pause that lasts longest.
        if (state.PausedUntil is not { } paused || until > paused)
        {
            state.PausedUntil = until;
            state.PauseReason = outcome.ToString();
            state.PauseChallengeType = challenge;
        }
        if (retryAfter is { } wait)
            state.RetryAfterUntil = Later(state.RetryAfterUntil, clock.UtcNow + wait);
        state.AdaptiveDelayMilliseconds = (int)Math.Min(Math.Max(state.AdaptiveDelayMilliseconds * 2L, (long)options.MinimumDelay.TotalMilliseconds), 30000);
        return delay;
    }

    private static bool IsWebUri(Uri? uri) => uri is { IsAbsoluteUri: true }
        && uri.UserInfo.Length == 0 && uri.Scheme is "http" or "https";

    private static bool IsSafeRedirect(Uri from, Uri? to) => IsWebUri(to)
        && string.Equals(from.IdnHost.TrimEnd('.'), to!.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)
        && (from.Scheme != Uri.UriSchemeHttps || to.Scheme == Uri.UriSchemeHttps);

    private static bool ShouldFollowRedirect(HttpResponseMessage response) =>
        (int)response.StatusCode is 301 or 302 or 303 or 307 or 308
        && !GenericChallengeDetector.HasCloudflareChallenge(Headers(response));

    private static bool IsBlockedDestination(Exception error)
    {
        for (Exception? cause = error; cause is not null; cause = cause.InnerException)
            if (cause is OutboundAddressBlockedException)
                return true;

        return false;
    }

    private static DateTimeOffset? Later(DateTimeOffset? left, DateTimeOffset? right) =>
        left is null ? right : right is null || left >= right ? left : right;

    private static DateTimeOffset Later(DateTimeOffset left, DateTimeOffset right) => left >= right ? left : right;

    private static TimeSpan Longer(TimeSpan left, TimeSpan right) => left >= right ? left : right;

    private TimeSpan? RetryAfter(HttpResponseMessage response) => GenericChallengeDetector.ParseRetryAfter(Headers(response), clock.UtcNow);

    private static IReadOnlyList<KeyValuePair<string, string>> Headers(HttpResponseMessage response) => response.Headers.Concat(response.Content.Headers)
        .SelectMany(header => header.Value.Select(value => new KeyValuePair<string, string>(header.Key, value))).ToArray();

    private static string Decode(byte[] body, string? charset)
    {
        if (!string.IsNullOrWhiteSpace(charset))
        {
            try { return Encoding.GetEncoding(charset.Trim('"')).GetString(body); }
            catch (ArgumentException) { /* Unknown charset: use the web's UTF-8 default. */ }
        }

        return Encoding.UTF8.GetString(body);
    }

    private static HttpResponseMessage Synthetic(HttpRequestMessage request, FetchOutcomeType outcome, HttpStatusCode status,
        string message, TimeSpan? retryAfter = null, ChallengeType? challenge = null)
    {
        request.Options.Set(SourceFetchMetadata.ResponseKey, new(outcome, challenge, retryAfter, message));
        var response = new HttpResponseMessage(status) { RequestMessage = request, Content = new ByteArrayContent([]) };
        if (retryAfter is { } delay)
            response.Headers.RetryAfter = new RetryConditionHeaderValue(delay);

        return response;
    }

    /// <summary>Reads the outcome a stored pause records; an unreadable reason reads as rate limited.</summary>
    private static FetchOutcomeType PauseOutcome(string? reason) =>
        reason?.Contains(',') != true && Enum.TryParse<FetchOutcomeType>(reason, out var previous) ? previous : FetchOutcomeType.RateLimited;

    /// <summary>Names the check behind a stored pause; two outcomes have one kind each, whatever the store kept.</summary>
    private static ChallengeType? PauseChallenge(FetchOutcomeType outcome, ChallengeType? stored) => outcome switch
    {
        FetchOutcomeType.WaitingRoom => ChallengeType.WaitingRoom,
        FetchOutcomeType.LoginRequired => ChallengeType.LoginWall,
        _ => stored,
    };

    private const string NotAskedMessage = "The host's next start is too far off; the page was not requested.";

    private const string DecodeMessage = "The response used a content encoding the fetcher cannot decode, or its encoded body was corrupt.";

    private sealed class ResponseTooLargeException : Exception;

    private sealed class ResponseDecodeException : Exception;
}
