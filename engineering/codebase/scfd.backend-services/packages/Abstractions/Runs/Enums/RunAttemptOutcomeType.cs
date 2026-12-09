using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Runs.Enums;

/// <summary>Refers to how one attempt of a run step ended.</summary>
/// <remarks>It carries every <see cref="FetchOutcomeType"/> a step answers, under the same name, plus the two
/// ends the engine records itself.</remarks>
public enum RunAttemptOutcomeType
{
    /// <summary>Refers to a step whose content arrived.</summary>
    Ok,

    /// <summary>Refers to a target that says it no longer exists.</summary>
    Gone,

    /// <summary>Refers to a path <c>robots.txt</c> disallows.</summary>
    RobotsDisallowed,

    /// <summary>Refers to a source whose permission does not allow scheduling.</summary>
    Restricted,

    /// <summary>Refers to a challenge in the way.</summary>
    Challenge,

    /// <summary>Refers to a waiting room or queue in the way.</summary>
    WaitingRoom,

    /// <summary>Refers to a host that refused.</summary>
    Blocked,

    /// <summary>Refers to a host that throttled.</summary>
    RateLimited,

    /// <summary>Refers to a page that needs a browser to show its content.</summary>
    RenderRequired,

    /// <summary>Refers to a connection that failed.</summary>
    NetworkError,

    /// <summary>Refers to a fetch that timed out.</summary>
    FetchTimeout,

    /// <summary>Refers to a host that answered another error status.</summary>
    HttpError,

    /// <summary>Refers to content the step did not expect.</summary>
    UnexpectedContent,

    /// <summary>Refers to a response over the size limit.</summary>
    ResponseTooLarge,

    /// <summary>Refers to a redirect that left the source's scope or was unsafe.</summary>
    InvalidRedirect,

    /// <summary>Refers to a page that matched no known shape.</summary>
    Unrecognized,

    /// <summary>Refers to a route that is not approved.</summary>
    NotApproved,

    /// <summary>Refers to a provider run that failed.</summary>
    ProviderFailed,

    /// <summary>Refers to a quota that ran out.</summary>
    QuotaExhausted,

    /// <summary>Refers to a step whose estimate does not fit the budget.</summary>
    BudgetExceeded,

    /// <summary>Refers to a step missing a capability, such as the renderer.</summary>
    CapabilityUnavailable,

    /// <summary>Refers to a host that asked to sign in.</summary>
    LoginRequired,

    /// <summary>Refers to a body with an unsupported or corrupt content encoding.</summary>
    DecodeError,

    /// <summary>Refers to an attempt whose worker lease expired.</summary>
    Interrupted,

    /// <summary>Refers to an attempt ended by cancelling its run.</summary>
    Cancelled,
}
