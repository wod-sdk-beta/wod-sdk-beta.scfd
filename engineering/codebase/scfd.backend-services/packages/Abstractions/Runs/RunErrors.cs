using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the errors every form of the run broker returns alike.</summary>
public static class RunErrors
{
    /// <summary>Holds the message key for an invalid page token.</summary>
    public const string PageTokenInvalidKey = "PageTokenInvalid";

    /// <summary>Creates the error for an unknown run.</summary>
    public static AppError NotFound()
    {
        return RunErrorTexts.NotFound.ToError(AppErrorType.NotFound);
    }

    /// <summary>Builds the <c>Validation</c> error of a malformed or foreign page token.</summary>
    /// <returns>The error, keyed <see cref="PageTokenInvalidKey"/> for the HTTP problem.</returns>
    public static AppError PageTokenInvalid()
    {
        return RunErrorTexts.PageTokenInvalid.ToError(AppErrorType.Validation);
    }

    /// <summary>Builds the <c>Validation</c> error of a range whose <c>from</c> is not before its <c>to</c>.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeInvalid()
    {
        return RunErrorTexts.RangeInvalid.ToError(AppErrorType.Validation);
    }

    /// <summary>Tells whether a query's range is empty or reversed: <c>from</c> is not before <c>to</c>.</summary>
    /// <param name="query">The query.</param>
    /// <returns>Whether every form refuses it with <see cref="RangeInvalid"/>.</returns>
    public static bool IsRangeInvalid(ContentSourceRunQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return query.From is { } from && query.To is { } to && from >= to;
    }

    /// <summary>Builds the <c>Validation</c> error of a list outside <see cref="RunListConstants"/>' bounds.</summary>
    /// <param name="pipelineCount">How many distinct pipelines the call names; zero reads every pipeline.</param>
    /// <param name="limit">How many runs of each pipeline the call asks for.</param>
    /// <returns>The error, or null when the call is within the bounds.</returns>
    public static AppError? ListInvalid(int pipelineCount, int limit)
    {
        return limit is < 1 or > RunListConstants.MaxLimit
            ? RequestLimitErrorTexts.OutOfRange.ToError(AppErrorType.Validation, [("From", 1), ("To", RunListConstants.MaxLimit)])
            : pipelineCount > RunListConstants.MaxNamedPipelines
                ? RunErrorTexts.TooManyPipelines.ToError(AppErrorType.Validation, [("max", RunListConstants.MaxNamedPipelines)])
                : null;
    }

    /// <summary>Creates the error for a page of attempts outside its bounds.</summary>
    public static AppError AttemptPageInvalid()
    {
        return RunErrorTexts.AttemptPageInvalid.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a work kind that is not a member of the enum.</summary>
    public static AppError WorkKindUnknown()
    {
        return RunErrorTexts.WorkKindUnknown.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a source address its adapter cannot give.</summary>
    public static AppError SourceAddressInvalid()
    {
        return RunErrorTexts.SourceAddressInvalid.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a source that cannot be read now.</summary>
    public static AppError SourceUnavailable()
    {
        return RunErrorTexts.SourceUnavailable.ToError(AppErrorType.Forbidden);
    }

    /// <summary>Creates the error for a source that is only imported into.</summary>
    public static AppError SourceImportOnly()
    {
        return RunErrorTexts.SourceImportOnly.ToError(AppErrorType.Forbidden);
    }

    /// <summary>Creates the error for a source whose package this host does not carry.</summary>
    public static AppError SourcePackageNotLoaded()
    {
        return RunErrorTexts.SourcePackageNotLoaded.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a pipeline that is not active.</summary>
    public static AppError PipelineInactive()
    {
        return RunErrorTexts.PipelineInactive.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a pause or resume the source's status forbids.</summary>
    public static AppError PipelineStateLocked()
    {
        return RunErrorTexts.PipelineStateLocked.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a pipeline URL outside its source's host.</summary>
    public static AppError PipelineUrlOffHost()
    {
        return RunErrorTexts.PipelineUrlOffHost.ToError(AppErrorType.Validation);
    }

    /// <summary>Creates the error for a stage that is turned off.</summary>
    public static AppError StageDisabled()
    {
        return RunErrorTexts.StageDisabled.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a capture run with no work due.</summary>
    public static AppError NothingToCollect()
    {
        return RunErrorTexts.NothingToCollect.ToError(AppErrorType.Conflict);
    }

    /// <summary>Creates the error for a processing run with no work due.</summary>
    public static AppError NothingToProcess()
    {
        return RunErrorTexts.NothingToProcess.ToError(AppErrorType.Conflict);
    }
}
