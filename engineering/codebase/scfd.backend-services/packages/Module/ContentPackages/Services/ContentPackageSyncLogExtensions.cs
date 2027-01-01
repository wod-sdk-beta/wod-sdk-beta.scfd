using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

/// <summary>Extends the logging of the content package sync, which reports each outcome once.</summary>
/// <remarks>Described in <c>engineering/sources.md</c>.</remarks>
internal static partial class ContentPackageSyncLogExtensions
{
    /// <summary>The exception data key that marks a thrown failure as already logged.</summary>
    public const string ReportedKey = "scfd.content-package-sync.reported";

    private const int MaxLoggedItems = 10;

    /// <summary>Logs the failure that stopped a sync, as its stage, its keys, its type and capped failure codes.</summary>
    /// <param name="logger">The sync boundary's logger.</param>
    /// <param name="error">The failure; no message, value or metadata of it reaches the event.</param>
    public static void SyncFailed(this ILogger logger, AppError error)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(error);

        if (error is not ContentPackageSyncError sync)
        {
            logger.SyncFailed(null, null, null, error.Type, 0, string.Empty);
            return;
        }

        string[] failures =
        [
            .. sync.Failures.Select(failure => Describe(failure)),
            .. sync.Cause is { } cause ? new[] { Describe(null, "Cause", cause) } : [],
        ];
        logger.SyncFailed(
            sync.StageType,
            sync.ContentSourceKey?.Value,
            sync.ContentPublisherKey?.Value,
            sync.Type,
            failures.Length,
            string.Join(';', failures.Take(MaxLoggedItems)));
    }

    /// <summary>Logs the summary of a committed sync.</summary>
    /// <param name="logger">The sync boundary's logger.</param>
    /// <param name="publisherInsertedCount">The number of publishers inserted.</param>
    /// <param name="publisherUpdatedCount">The number of publishers updated.</param>
    /// <param name="sourceInsertedCount">The number of sources inserted.</param>
    /// <param name="sourceUpdatedCount">The number of sources updated.</param>
    /// <param name="categoryInsertedCount">The number of category rows inserted.</param>
    /// <param name="categoryUpdatedCount">The number of category rows updated.</param>
    /// <param name="pipelineTargetInsertedCount">The number of plan targets that got a new pipeline.</param>
    /// <param name="pipelineTargetUpdatedCount">The number of plan targets whose pipeline was adopted or changed.</param>
    /// <param name="elapsedMs">The duration of the sync.</param>
    [LoggerMessage(EventId = 2102, Level = LogLevel.Information, Message = "Content packages synced: publishers "
        + "{PublisherInsertedCount} inserted, {PublisherUpdatedCount} updated; sources "
        + "{SourceInsertedCount} inserted, {SourceUpdatedCount} updated; categories "
        + "{CategoryInsertedCount} inserted, {CategoryUpdatedCount} updated; pipeline targets "
        + "{PipelineTargetInsertedCount} inserted, {PipelineTargetUpdatedCount} updated in {ElapsedMs}ms")]
    public static partial void Synced(
        this ILogger logger,
        int publisherInsertedCount,
        int publisherUpdatedCount,
        int sourceInsertedCount,
        int sourceUpdatedCount,
        int categoryInsertedCount,
        int categoryUpdatedCount,
        int pipelineTargetInsertedCount,
        int pipelineTargetUpdatedCount,
        long elapsedMs);

    /// <summary>Logs the stored plan targets no loaded plan declares, as their count and capped keys.</summary>
    /// <param name="logger">The sync boundary's logger.</param>
    /// <param name="targets">Every target as its source key and target key.</param>
    public static void PipelineTargetsUndeclared(this ILogger logger, IReadOnlyList<string> targets)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(targets);

        logger.UndeclaredTargetsFound(targets.Count, string.Join(", ", targets.Take(MaxLoggedItems)));
    }

    [LoggerMessage(EventId = 2106, EventName = nameof(PipelineTargetsUndeclared), Level = LogLevel.Warning,
        Message = "{TargetCount} stored pipeline targets are declared by no loaded "
            + "plan: {Targets}; each keeps its rows and runs while its schedules are on, so turn them off to stop it")]
    private static partial void UndeclaredTargetsFound(
        this ILogger logger,
        int targetCount,
        string targets);

    /// <summary>Logs a commit whose acknowledgement was lost, so its outcome is unknown.</summary>
    /// <param name="logger">The coordinator's logger.</param>
    /// <param name="exceptionType">The type of the exception the commit threw.</param>
    [LoggerMessage(EventId = 2104, Level = LogLevel.Error, Message = "Content package sync commit ended with {ExceptionType}; "
        + "its outcome is unknown, so reconcile the stored rows by key before running the sync again")]
    public static partial void CommitOutcomeUnknown(this ILogger logger, string exceptionType);

    /// <summary>Logs a sync that threw, by the exception's type alone.</summary>
    /// <param name="logger">The sync boundary's logger.</param>
    /// <param name="exceptionType">The type of the thrown exception; its message never reaches the event.</param>
    [LoggerMessage(EventId = 2105, Level = LogLevel.Error, Message = "Content package sync threw {ExceptionType}")]
    public static partial void SyncThrew(this ILogger logger, string exceptionType);

    [LoggerMessage(EventId = 2103, Level = LogLevel.Error, Message = "Content package sync failed in phase {Phase} with "
        + "{ErrorType} for content source {ContentSourceKey} and content publisher {ContentPublisherKey}; nothing was committed; "
        + "{FailureCount} failures: {Failures}")]
    private static partial void SyncFailed(
        this ILogger logger,
        ContentPackageSyncStageType? phase,
        string? contentSourceKey,
        string? contentPublisherKey,
        AppErrorType errorType,
        int failureCount,
        string failures);

    private static string Describe(RangeWriteFailureModel failure)
    {
        return Describe((failure as IndexedRangeWriteFailureModel)?.InputIndex, failure.Type.ToString(), failure.Error);
    }

    private static string Describe(
        int? position,
        string kind,
        AppError error)
    {
        var codes = error is ValidationError validation
            ? string.Join('+', validation.Failures.Select(field => field.Code).Distinct().Take(MaxLoggedItems))
            : string.Empty;

        return $"{(position is { } index ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")}:{kind}:{error.Type}:{codes}";
    }
}
