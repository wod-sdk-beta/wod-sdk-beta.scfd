using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Holds the SQL of a post link's observation: its check capability, check log, schedule, state and state events
/// (<c>scfd.post_links</c>, <c>scfd.link_check_log</c>, <c>scfd.link_schedule</c>, <c>scfd.link_events</c>).</summary>
internal static class PostgresLinkRepository
{
    /// <summary>Reads whether the link can be checked: it is not retired, its capability is not none and its source is active and open.</summary>
    internal static async Task<bool> IsCheckableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid linkId, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.post_links l JOIN scfd.post_sources s ON s.id=l.post_source_id
            WHERE l.id=@link AND l.check_capability<>'none' AND l.retired_at IS NULL AND s.state='active' AND s.permission IN ('open','granted')
            """, ct, ("link", linkId)) is not null;

    /// <summary>Logs a direct-fetch check of the link, once per run; returns the rows written (0 when the run already logged it).</summary>
    internal static Task<int> LogCheckAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid linkId, DateTimeOffset now,
        LinkObservation observation, Guid? runId, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.link_check_log(id,link_id,checked_at,method,outcome,http_status,run_id,evidence)
            VALUES(@id,@link,@now,'direct_fetch',@outcome,@status,@run,jsonb_build_object('reason',CAST(@reason AS text)))
            ON CONFLICT(link_id,run_id) WHERE run_id IS NOT NULL DO NOTHING
            """, ct, ("id", Guid.CreateVersion7(now)), ("link", linkId),
            ("now", now), ("outcome", observation.Signal.ToString()), ("status", observation.HttpStatus is { } status ? (short)status : null),
            ("run", runId), ("reason", observation.Reason));

    /// <summary>Records a check on the link's schedule and returns its consecutive missing count.</summary>
    internal static async Task<int> RecordCheckAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid linkId, DateTimeOffset now,
        LinkSignal signal, CancellationToken ct) =>
        Convert.ToInt32(await connection.ScalarAsync(transaction, """
            UPDATE scfd.link_schedule SET last_checked_at=@now,check_count=check_count+1,
                consecutive_missing=CASE WHEN @present THEN 0 ELSE consecutive_missing+1 END,last_outcome=@outcome,
                last_seen_at=CASE WHEN @present THEN @now ELSE last_seen_at END,next_check_at=@next,is_due=true
            WHERE link_id=@link RETURNING consecutive_missing
            """, ct, ("now", now), ("present", signal == LinkSignal.Present),
            ("outcome", signal.ToString()), ("next", now.AddHours(6)), ("link", linkId)));

    /// <summary>Moves the link to a state and writes the state event.</summary>
    internal static Task<int> SetStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid linkId, LinkState from, LinkState next,
        string reason, Guid? runId, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            UPDATE scfd.post_links SET state=@state,state_since=@now,last_updated_at=@now,
                gone_at=CASE WHEN @state='gone' THEN @now ELSE NULL END,
                relist_count=relist_count+CASE WHEN @state='relisted' THEN 1 ELSE 0 END WHERE id=@link;
            INSERT INTO scfd.link_events(id,link_id,at,from_state,to_state,reason,run_id)
            VALUES(@id,@link,@now,@from,@state,@reason,@run)
            """, ct, ("state", next.ToString().ToLowerInvariant()), ("now", now), ("link", linkId),
            ("id", Guid.CreateVersion7(now)), ("from", from.ToString().ToLowerInvariant()),
            ("reason", reason), ("run", runId));
}
