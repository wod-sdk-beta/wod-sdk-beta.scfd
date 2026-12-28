namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Refers to what a host or platform answered a step — the second of the three outcome levels.</summary>
/// <remarks>Only <see cref="Gone"/> is an authoritative negative; a challenge is never a deletion.</remarks>
public enum FetchOutcomeType
{
    /// <summary>The content arrived.</summary>
    Ok,

    /// <summary>The target says it no longer exists, such as a 410 or a 404 on a direct fetch.</summary>
    Gone,

    /// <summary><c>robots.txt</c> disallows the path and the source obeys it.</summary>
    RobotsDisallowed,

    /// <summary>The platform or the law (451) restricts access to the content.</summary>
    Restricted,

    /// <summary>A challenge stood in the way; the signal carries its kind, and the host backs off.</summary>
    Challenge,

    /// <summary>A waiting room or queue stood in the way; the host backs off.</summary>
    WaitingRoom,

    /// <summary>The host refused (401, 403); the host backs off.</summary>
    Blocked,

    /// <summary>The host throttled (429, 503 with <c>Retry-After</c>); wait at least as long as it asked.</summary>
    RateLimited,

    /// <summary>The page is a shell that needs a browser to show its content.</summary>
    RenderRequired,

    /// <summary>The connection failed.</summary>
    NetworkError,

    /// <summary>The fetch timed out.</summary>
    FetchTimeout,

    /// <summary>The host answered another error status.</summary>
    HttpError,

    /// <summary>The content was not what the step expected.</summary>
    UnexpectedContent,

    /// <summary>The response exceeded the size limit.</summary>
    ResponseTooLarge,

    /// <summary>A redirect left the source's scope or was unsafe.</summary>
    InvalidRedirect,

    /// <summary>The page matched no known shape; a sample is kept.</summary>
    Unrecognized,

    /// <summary>The route is not approved.</summary>
    NotApproved,

    /// <summary>The provider's run failed.</summary>
    ProviderFailed,

    /// <summary>A quota ran out.</summary>
    QuotaExhausted,

    /// <summary>The step's estimate does not fit the budget.</summary>
    BudgetExceeded,

    /// <summary>A capability the step needs, such as the renderer, is not bound.</summary>
    CapabilityUnavailable,

    /// <summary>The host asked to sign in; SCFD never signs in, so the content stays out of reach.</summary>
    LoginRequired,

    /// <summary>The body used an unsupported content encoding or a corrupt stream; the host is not paused.</summary>
    DecodeError,
}
