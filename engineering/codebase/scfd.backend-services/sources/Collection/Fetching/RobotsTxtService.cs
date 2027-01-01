using System.Net;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Reads an origin's <c>robots.txt</c> when it is due, keeps its answer and judges pages by it.</summary>
/// <remarks>Every member runs under the host's lock, which its caller holds.</remarks>
internal sealed class RobotsTxtService(
    SourceFetchOptions options,
    IChallengeDetector challenges,
    IUtcClock clock,
    RouteRobotsCache robotsByRoute)
{
    private readonly FetchRouteClient _client = new(options, challenges, clock);
    private readonly HostPacingPolicy _pacing = new(options, clock);

    /// <summary>Gets the answers the fetch reads and writes: the host's, its route's or the fetch's own.</summary>
    internal RobotsAnswers AnswersFor(RunningFetch fetch, FetchHostState state)
    {
        var route = fetch.Route!;
        bool isAnonymous = route.Cookies is null && !fetch.Request.Headers.Contains("Authorization") && !fetch.Request.Headers.Contains("Cookie");
        bool isShared = !route.IsPrivate && isAnonymous;
        bool isKept = isShared || route.IsRobotsCachedByRoute && isAnonymous;

        return new(isShared ? state.Robots : isKept ? robotsByRoute.For(fetch.Host, route.RouteKey) : fetch.Robots, isShared, isKept);
    }

    /// <summary>Gets the URL to read before a page of the origin; null while its answer is kept.</summary>
    /// <param name="origin">The page's scheme, host and port.</param>
    /// <param name="answer">The kept answer; null when there is none.</param>
    /// <param name="gap">The host's gap, which lengthens how long rules are kept.</param>
    /// <param name="now">The current time.</param>
    internal Uri? NextRead(
        string origin,
        RobotsAnswer? answer,
        TimeSpan gap,
        DateTimeOffset now)
    {
        return answer is null || answer.CachedAt + Lifetime(answer, gap) <= now ? new Uri(origin + "/robots.txt") : answer.RedirectsTo;
    }

    /// <summary>Judges a page by the origin's kept answer; a server error pauses the host.</summary>
    /// <returns>The refusal that ends the fetch, or null when the rules allow the page.</returns>
    internal HttpResponseMessage? Refuse(
        RunningFetch fetch,
        Uri uri,
        FetchHostState state,
        RobotsAnswer answer,
        RobotsRules rules,
        bool isShared,
        TimeSpan gap,
        DateTimeOffset now)
    {
        if (answer.Status >= 500)
        {
            TimeSpan asked = state.RetryAfterUntil - now ?? TimeSpan.Zero;
            TimeSpan delay = _pacing.Pause(state, FetchOutcomeType.HttpError, null, WaitRules.Longer(TimeSpan.FromMinutes(5), asked));
            return SyntheticResponseFactory.Create(fetch.Request, FetchOutcomeType.HttpError, HttpStatusCode.ServiceUnavailable,
                FetchTexts.RobotsUnavailable.ToText(), delay);
        }

        if (isShared)
            state.CrawlDelaySeconds = rules.CrawlDelay is { } crawlDelay ? (int)Math.Ceiling(crawlDelay.TotalSeconds) : null;
        if (rules.IsAllowed(uri))
            return null;

        // A robots.txt that is itself refused closes the whole host, so the refusal names the wait; a rule names none.
        TimeSpan? closed = answer.Status is 401 or 403
            ? WaitRules.Longer(answer.CachedAt + Lifetime(answer, gap) - now, state.PausedUntil - now ?? TimeSpan.Zero) : null;
        return SyntheticResponseFactory.Create(fetch.Request, FetchOutcomeType.RobotsDisallowed, HttpStatusCode.Forbidden,
            FetchTexts.RobotsDisallowed.ToText(), closed);
    }

    /// <summary>Sends one robots request and keeps its answer, or the redirect the next turn follows.</summary>
    /// <returns>The refusal that ends the fetch, or null when the answer was kept.</returns>
    internal async Task<HttpResponseMessage?> ReadAsync(
        RunningFetch fetch,
        Uri target,
        string origin,
        RobotsAnswer? followed,
        IDictionary<string, RobotsAnswer> robots,
        FetchHostState state,
        CancellationToken cancellationToken)
    {
        var route = fetch.Route!;

        if (!route.IsAllowed(target))
            throw new FetchTransportUnavailableException("The configured route does not allow this origin.");

        int redirects = followed?.RedirectsTo == target ? followed.Redirects : 0;
        using var message = _client.CreateMessage(target, route, HttpMethod.Get, null, null);
        message.Options.Set(SourceFetchMetadata.RobotsKey, true);
        using var response = await _client.SendAsync(message, target, route, HttpMethod.Get, null, fetch.Counters, cancellationToken);
        int status = (int)response.StatusCode;
        TimeSpan? retryAfter = response.RetryAfter(clock.UtcNow);

        // Whatever robots.txt answers, the wait it asks for holds back the next request.
        if (retryAfter is { } asked)
            _pacing.HoldBack(state, asked, fetch.Counters);

        if (DestinationRules.ShouldFollowRedirect(response))
        {
            Uri? next = DestinationRules.RedirectTarget(target, response);

            if (redirects >= options.MaximumRedirects || !DestinationRules.IsSafeRedirect(target, next) || !route.IsAllowed(next))
            {
                robots.Remove(origin);
                return SyntheticResponseFactory.Create(fetch.Request, FetchOutcomeType.InvalidRedirect, HttpStatusCode.BadGateway, FetchTexts.RobotsLeftHost.ToText());
            }

            robots[origin] = new(status, null, clock.UtcNow, next, redirects + 1);
            return null;
        }

        byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var verdict = response.FindChallenge(challenges, target, target, body);

        // A bare 401 or 403 is robots' own refusal of every path, judged below; a gate is about a page, not about rules.
        if (verdict is not null && HostPauseRules.ShouldPauseHost(verdict.OutcomeType, status, verdict.RetryAfter)
            && (verdict.OutcomeType != FetchOutcomeType.Blocked || status is not (401 or 403)))
        {
            TimeSpan wait = _pacing.Pause(state, verdict.OutcomeType, verdict.Type, verdict.RetryAfter);
            return SyntheticResponseFactory.Create(fetch.Request, verdict.OutcomeType, response.StatusCode, FetchTexts.RobotsRefused.ToText(), wait, verdict.Type);
        }

        robots[origin] = new(status, status is 401 or 403 ? "User-agent: *\nDisallow: /"
            : status is >= 400 and < 500 ? string.Empty : response.DecodeText(body), clock.UtcNow, null, redirects);
        if (status is 401 or 403)
            _pacing.Pause(state, FetchOutcomeType.RobotsDisallowed, null, retryAfter);

        return null;
    }

    /// <summary>Gets how long a robots answer is kept: an error or a refusal briefly, rules for the cache time.</summary>
    private TimeSpan Lifetime(RobotsAnswer answer, TimeSpan gap)
    {
        return answer.Status >= 500 ? TimeSpan.FromMinutes(5)
            : answer.Status is 401 or 403 ? options.RefusalBackoff
            // A delay as long as the cache would give every start to robots.txt and none to a page.
            : options.RobotsCacheDuration + gap;
    }
}
