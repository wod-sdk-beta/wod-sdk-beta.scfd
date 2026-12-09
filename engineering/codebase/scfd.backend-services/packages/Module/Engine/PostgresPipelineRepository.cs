using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over a pipeline's run state in <c>scfd.pipelines</c>.</summary>
internal static class PostgresPipelineRepository
{
    /// <summary>Pauses a pipeline for the operator, or resumes it; a resume needs its source open or granted, active and on.
    /// Returns the rows changed, zero when the pipeline's state or its source's permission refuses the change.</summary>
    internal static async Task<int> SetPausedAsync(NpgsqlConnection connection, Guid pipelineId, bool isPaused, DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(null,
            $"""
            UPDATE scfd.pipelines p SET status=@state,pause_reason_type=@reason,state_since=@now
            FROM scfd.post_sources s WHERE p.id=@id AND s.id=p.post_source_id
              AND (p.status='active' OR (p.status='paused' AND p.pause_reason_type='operator'))
              AND (@paused OR (s.permission IN ('open','granted') AND s.status='active' AND NOT {CatalogGate.PostSourceOff}))
            """, ct, ("id", pipelineId), ("paused", isPaused), ("state", isPaused ? "paused" : "active"),
            ("reason", isPaused ? "operator" : null), ("now", now));
}
