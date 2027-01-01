using Microsoft.Extensions.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Opens the logging scope of one row of post work.</summary>
internal static class PostWorkLogExtensions
{
    /// <summary>Puts the claimed row's ids on every entry written until the returned scope is disposed.</summary>
    internal static IDisposable? BeginClaimScope(this ILogger logger, PostWorkClaim claim)
    {
        return logger.BeginScope(new Dictionary<string, object?>
        {
            ["PostId"] = claim.PostId,
            ["ReprocessingRunId"] = claim.RunId,
            ["LeaseOwner"] = claim.Owner,
        });
    }
}
