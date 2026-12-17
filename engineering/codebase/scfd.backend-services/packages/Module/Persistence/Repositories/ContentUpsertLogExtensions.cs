using Microsoft.Extensions.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;

/// <summary>Extends the logging of content range writes.</summary>
internal static partial class ContentUpsertLogExtensions
{
    /// <summary>Logs the summary of one completed range upsert.</summary>
    /// <param name="logger">The repository's logger.</param>
    /// <param name="entityType">The name of the stored entity type.</param>
    /// <param name="insertedCount">The number of rows inserted.</param>
    /// <param name="updatedCount">The number of rows updated.</param>
    /// <param name="unchangedCount">The number of rows that already held the submitted values.</param>
    /// <param name="rejectedCount">The number of inputs validation rejected.</param>
    /// <param name="failedCount">The number of inputs whose own write failed.</param>
    /// <param name="isProvisional">Whether the rows still wait for the caller's commit.</param>
    /// <param name="elapsedMs">The duration of the call.</param>
    [LoggerMessage(EventId = 2101, Level = LogLevel.Debug, Message = "{EntityType} range upserted: {InsertedCount} "
        + "inserted, {UpdatedCount} updated, {UnchangedCount} unchanged, {RejectedCount} rejected, {FailedCount} "
        + "failed in {ElapsedMs}ms, provisional {IsProvisional}")]
    public static partial void RangeUpserted(
        this ILogger logger,
        string entityType,
        int insertedCount,
        int updatedCount,
        int unchangedCount,
        int rejectedCount,
        int failedCount,
        bool isProvisional,
        long elapsedMs);
}
