using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over a pipeline's run state in <c>scfd.pipelines</c>.</summary>
internal static class PostgresPipelineRepository
{
    /// <summary>Pauses or resumes a pipeline for the operator; returns the rows changed, zero when refused.</summary>
    internal static async Task<int> SetPausedAsync(NpgsqlConnection connection, Guid pipelineId, bool isPaused, DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(null,
            $"""
            UPDATE scfd.pipelines p SET status=@state,pause_reason_type=@reason,state_since=@now
            FROM scfd.content_source_settings s WHERE p.id=@id AND s.content_source_id=p.content_source_id
              AND (p.status='active' OR (p.status='paused' AND p.pause_reason_type='operator'))
              AND (@paused OR (s.status='active' AND NOT {CatalogGate.ContentSourceOff}))
            """, ct, ("id", pipelineId), ("paused", isPaused), ("state", isPaused ? "paused" : "active"),
            ("reason", isPaused ? "operator" : null), ("now", now));
}
