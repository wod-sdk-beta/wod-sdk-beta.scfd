using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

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
