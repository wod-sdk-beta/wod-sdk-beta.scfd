using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Maps a <c>scfd.runs</c> row to a <see cref="RunModel"/>.</summary>
internal static class RunMapper
{
    /// <summary>Maps the reader's current row, selected as <see cref="RunSqlConstants.Columns"/>.</summary>
    /// <param name="reader">The reader positioned on the row.</param>
    /// <returns>The run the contract returns.</returns>
    internal static RunModel ToModel(NpgsqlDataReader reader)
    {
        return new RunModel
        {
            Id = reader.GetGuid(0), PipelineId = reader.GetGuid(1),
            Type = SnakeCaseEnum<WorkType>.Parse(reader.GetString(2)),
            Status = SnakeCaseEnum<RunStatus>.Parse(reader.GetString(3)),
            QueuedAtUtc = reader.GetFieldValue<DateTimeOffset>(4),
            StartedAtUtc = reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5),
            FinishedAtUtc = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6),
            Discovered = reader.GetInt32(7), Captured = reader.GetInt32(8), Unchanged = reader.GetInt32(9),
            Failed = reader.GetInt32(10), Pages = reader.GetInt32(11), Requests = reader.GetInt32(12), Bytes = reader.GetInt64(13),
            FetchOutcomeType = reader.IsDBNull(14) ? null : SnakeCaseEnum<FetchOutcomeType>.Parse(reader.GetString(14)),
            CompletionReasonType = reader.IsDBNull(15) ? null : SnakeCaseEnum<RunReasonType>.Parse(reader.GetString(15)),
            Message = reader.IsDBNull(16) ? null : reader.GetString(16),
            NewPosts = reader.IsDBNull(17) ? null : reader.GetInt32(17),
            TriggerType = SnakeCaseEnum<RunTriggerType>.Parse(reader.GetString(18)),
        };
    }
}
