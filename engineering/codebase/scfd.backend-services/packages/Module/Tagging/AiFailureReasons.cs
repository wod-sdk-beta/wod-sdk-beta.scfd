using System.Text.Json;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Maps an AI run to its failure reason and a reason to its one camelCase text.</summary>
internal static class AiFailureReasons
{
    /// <summary>Returns the camelCase text a reason is stored and sent as, such as <c>schemaInvalid</c>.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The text.</returns>
    internal static string Text(AiFailureReasonType reason)
    {
        return JsonNamingPolicy.CamelCase.ConvertName(reason.ToString());
    }

    /// <summary>Returns why a run produced no answer, from its outcome and its last attempt's error.</summary>
    /// <param name="run">The run.</param>
    /// <returns>The reason.</returns>
    internal static AiFailureReasonType Of(AiRunModel run)
    {
        return run.Outcome switch
        {
            AiOutcome.SchemaInvalid => AiFailureReasonType.SchemaInvalid,
            AiOutcome.Refused => AiFailureReasonType.Refused,
            _ => (run.Attempts.Count > 0 ? run.Final.ErrorKind : null) switch
            {
                AiErrorKind.NotConfigured => AiFailureReasonType.NotConfigured,
                AiErrorKind.Unauthorized => AiFailureReasonType.Unauthorized,
                AiErrorKind.RateLimited => AiFailureReasonType.RateLimited,
                AiErrorKind.Timeout => AiFailureReasonType.Timeout,
                AiErrorKind.Network => AiFailureReasonType.Network,
                AiErrorKind.Unavailable => AiFailureReasonType.ProviderUnavailable,
                AiErrorKind.BadRequest => AiFailureReasonType.BadRequest,
                _ => AiFailureReasonType.ProviderFailed,
            },
        };
    }
}
