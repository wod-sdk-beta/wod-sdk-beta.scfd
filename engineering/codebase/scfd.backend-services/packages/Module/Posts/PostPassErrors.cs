using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Builds the errors more than one AI pass returns.</summary>
internal static class PostPassErrors
{
    /// <summary>Builds the refusal of a host without the shared AI runner.</summary>
    internal static AppError AiRunnerMissing() => PostPassErrorTexts.AiRunnerMissing.ToError(AppErrorType.Conflict);

    /// <summary>Builds the error of a post that is unknown, merged or purged.</summary>
    internal static AppError PostNotCurrent() => PostPassErrorTexts.PostNotCurrent.ToError(AppErrorType.NotFound);

    /// <summary>Builds the refusal of a post whose source has model processing off.</summary>
    internal static AppError ModelProcessingOff() => PostPassErrorTexts.ModelProcessingOff.ToError(AppErrorType.Forbidden);
}
