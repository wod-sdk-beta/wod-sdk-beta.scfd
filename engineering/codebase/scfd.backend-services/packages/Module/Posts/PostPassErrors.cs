using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Builds the errors more than one AI pass returns.</summary>
internal static class PostPassErrors
{
    /// <summary>Builds the refusal of a host without the shared AI runner.</summary>
    internal static AppError AiRunnerMissing()
    {
        return PostPassErrorTexts.AiRunnerMissing.ToError(AppErrorType.Conflict);
    }

    /// <summary>Builds the error of a post that is unknown, merged or purged.</summary>
    internal static AppError PostNotCurrent()
    {
        return PostPassErrorTexts.PostNotCurrent.ToError(AppErrorType.NotFound);
    }
}
