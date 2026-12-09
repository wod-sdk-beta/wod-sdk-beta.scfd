namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

/// <summary>Refers to why a model pass has no answer.</summary>
public enum AiFailureReasonType
{
    /// <summary>Refers to an answer that broke the output schema.</summary>
    SchemaInvalid,

    /// <summary>Refers to a model that refused.</summary>
    Refused,

    /// <summary>Refers to a provider that is not configured.</summary>
    NotConfigured,

    /// <summary>Refers to a credential the provider rejected.</summary>
    Unauthorized,

    /// <summary>Refers to a call the provider throttled.</summary>
    RateLimited,

    /// <summary>Refers to a call that timed out.</summary>
    Timeout,

    /// <summary>Refers to a connection that failed.</summary>
    Network,

    /// <summary>Refers to a provider that was unavailable.</summary>
    ProviderUnavailable,

    /// <summary>Refers to a request the provider rejected.</summary>
    BadRequest,

    /// <summary>Refers to a provider that failed in another way.</summary>
    ProviderFailed,

    /// <summary>Refers to a host that registered no AI module.</summary>
    AiUnavailable,

    /// <summary>Refers to a pass with no model chosen.</summary>
    NoModel,

    /// <summary>Refers to a spend guard at its hard limit.</summary>
    BudgetExhausted,

    /// <summary>Refers to a use case that is not registered.</summary>
    UseCaseMissing,

    /// <summary>Refers to a registered use case that does not fit the pass.</summary>
    UseCaseIncompatible,

    /// <summary>Refers to a use case with no prompt to run.</summary>
    PromptUnavailable,

    /// <summary>Refers to an answer that parsed and failed the pass's checks.</summary>
    AnswerInvalid,
}
