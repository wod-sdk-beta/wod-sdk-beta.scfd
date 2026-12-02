using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Names why an AI pass has no answer: a model call failed, or the pass could not make one. The post-tags and the
/// extraction pass store and report these, so the reason reads one way on every wire field and stored row.</summary>
internal enum AiFailureReason
{
    /// <summary>The answer broke the output schema.</summary>
    SchemaInvalid,

    /// <summary>The model refused.</summary>
    Refused,

    /// <summary>The provider is not configured.</summary>
    NotConfigured,

    /// <summary>The provider rejected the credential.</summary>
    Unauthorized,

    /// <summary>The provider throttled the call.</summary>
    RateLimited,

    /// <summary>The call timed out.</summary>
    Timeout,

    /// <summary>The connection failed.</summary>
    Network,

    /// <summary>The provider was unavailable.</summary>
    ProviderUnavailable,

    /// <summary>The provider rejected the request.</summary>
    BadRequest,

    /// <summary>The provider failed in another way.</summary>
    ProviderFailed,

    /// <summary>The host registered no AI module.</summary>
    AiUnavailable,

    /// <summary>No model is chosen for the pass.</summary>
    NoModel,

    /// <summary>The spend guard is at its hard limit.</summary>
    BudgetExhausted,

    /// <summary>The pass's use case is not registered.</summary>
    UseCaseMissing,

    /// <summary>The registered use case does not fit the pass.</summary>
    UseCaseIncompatible,

    /// <summary>The use case has no prompt to run.</summary>
    PromptUnavailable,

    /// <summary>The answer parsed but failed the pass's checks.</summary>
    AnswerInvalid,
}

/// <summary>Maps an AI run to its failure reason and a reason to its one camelCase text.</summary>
internal static class AiFailureReasons
{
    /// <summary>Returns the camelCase text a reason is stored and sent as, such as <c>schemaInvalid</c>.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The text.</returns>
    internal static string Text(AiFailureReason reason) => JsonNamingPolicy.CamelCase.ConvertName(reason.ToString());

    /// <summary>Returns why a run that did not produce an answer failed, from its outcome and its last attempt's error.</summary>
    /// <param name="run">The run.</param>
    /// <returns>The reason.</returns>
    internal static AiFailureReason Of(AiRunModel run) => run.Outcome switch
    {
        AiOutcome.SchemaInvalid => AiFailureReason.SchemaInvalid,
        AiOutcome.Refused => AiFailureReason.Refused,
        _ => (run.Attempts.Count > 0 ? run.Final.ErrorKind : null) switch
        {
            AiErrorKind.NotConfigured => AiFailureReason.NotConfigured,
            AiErrorKind.Unauthorized => AiFailureReason.Unauthorized,
            AiErrorKind.RateLimited => AiFailureReason.RateLimited,
            AiErrorKind.Timeout => AiFailureReason.Timeout,
            AiErrorKind.Network => AiFailureReason.Network,
            AiErrorKind.Unavailable => AiFailureReason.ProviderUnavailable,
            AiErrorKind.BadRequest => AiFailureReason.BadRequest,
            _ => AiFailureReason.ProviderFailed,
        },
    };
}
