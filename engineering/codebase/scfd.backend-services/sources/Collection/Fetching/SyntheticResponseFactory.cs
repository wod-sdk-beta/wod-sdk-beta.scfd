using System.Net;
using System.Net.Http.Headers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Builds the answers a fetch gives without a page, each with the outcome it stands for.</summary>
internal static class SyntheticResponseFactory
{
    /// <summary>Holds what a fetch says when its page was put off for the host's pace.</summary>
    internal const string NotAskedMessage = "The host's next start is too far off; the page was not requested.";

    /// <summary>Builds an empty answer and records its outcome on the request.</summary>
    internal static HttpResponseMessage Create(HttpRequestMessage request, FetchOutcomeType outcome, HttpStatusCode status,
        string message, TimeSpan? retryAfter = null, ChallengeType? challenge = null)
    {
        request.Options.Set(SourceFetchMetadata.ResponseKey, new(outcome, challenge, retryAfter, message));
        var response = new HttpResponseMessage(status) { RequestMessage = request, Content = new ByteArrayContent([]) };
        if (retryAfter is { } delay)
            response.Headers.RetryAfter = new RetryConditionHeaderValue(delay);

        return response;
    }

    /// <summary>Answers a fetch whose page was not asked for with the wait until it may be.</summary>
    /// <remarks>Described in <c>sources/Collection/README.md</c> § Fetching.</remarks>
    internal static HttpResponseMessage NotAsked(HttpRequestMessage request, TimeSpan wait, string message)
    {
        var response = Create(request, FetchOutcomeType.FetchTimeout, HttpStatusCode.RequestTimeout, message, wait);
        request.Options.Set(SourceFetchMetadata.ResponseKey, new(FetchOutcomeType.FetchTimeout, RetryAfter: wait, Message: message, IsDeferred: true));

        return response;
    }

    /// <summary>Answers a request the host's pause stops with the outcome that set it; null when open.</summary>
    internal static HttpResponseMessage? Paused(HttpRequestMessage request, FetchHostState state, DateTimeOffset now)
    {
        var pausedUntil = WaitRules.Later(state.PausedUntil, state.RetryAfterUntil);

        if (pausedUntil is not { } until || until <= now)
            return null;

        var outcome = PauseOutcome(state.PauseReason);
        if (outcome == FetchOutcomeType.FetchTimeout)
            return NotAsked(request, until - now, NotAskedMessage);

        return Create(request, outcome, outcome == FetchOutcomeType.RateLimited ? HttpStatusCode.TooManyRequests : HttpStatusCode.Forbidden,
            "Host remains paused after its previous response.", until - now, PauseChallenge(outcome, state.PauseChallengeType));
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
}
