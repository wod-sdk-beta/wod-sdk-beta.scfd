using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds the errors every form of the post brokers returns alike.</summary>
public static class PostErrors
{
    /// <summary>Creates the error for an unknown post.</summary>
    public static AppError NotFound()
    {
        return PostErrorTexts.NotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a capture of an unknown source.</summary>
    public static AppError SourceNotFound()
    {
        return PostErrorTexts.SourceNotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a capture whose run is of another source.</summary>
    public static AppError CaptureRunForeign()
    {
        return PostErrorTexts.CaptureRunForeign.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for an observation whose run is of another source.</summary>
    public static AppError ObservationRunForeign()
    {
        return PostErrorTexts.ObservationRunForeign.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for an observation of a link the source has not seen.</summary>
    public static AppError LinkNotFound()
    {
        return PostErrorTexts.LinkNotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a merge that names a post the store does not hold.</summary>
    public static AppError MergePostsNotFound()
    {
        return PostErrorTexts.MergePostsNotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Creates the error for a merge of a post that is already merged.</summary>
    public static AppError MergePostMerged()
    {
        return PostErrorTexts.MergePostMerged.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a merge while a merge of one of the posts is in effect.</summary>
    public static AppError MergeOpen()
    {
        return PostErrorTexts.MergeOpen.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for an unknown merge.</summary>
    public static AppError MergeNotFound()
    {
        return PostErrorTexts.MergeNotFound.ToError(AppErrorType.NotFound);
    }
}
