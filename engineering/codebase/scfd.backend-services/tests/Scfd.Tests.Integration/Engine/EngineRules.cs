using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Holds what the engine promises about its rows, each as a query of one line per broken row.</summary>
internal static class EngineRules
{
    /// <summary>Holds the statement that creates the memory of the runs that ended.</summary>
    internal const string CreateMemory = "CREATE TABLE ended_runs(id uuid PRIMARY KEY,digest text NOT NULL)";

    /// <summary>Holds the query of what a play reached.</summary>
    internal const string Reached = """
        SELECT ARRAY(SELECT 'a finished '||type FROM scfd.runs WHERE status IN ('completed','partial') UNION SELECT 'a paused lane' FROM scfd.host_lane WHERE paused_until IS NOT NULL
          UNION SELECT 'a claim that lost its lease' FROM scfd.step_attempts WHERE outcome='interrupted' AND message='Worker lease expired.')
        """;

    // A late result may still add what it cost, so a run is compared without the counters of its spending.
    private const string RunRow = "(to_jsonb(r)-'{requests,bytes,cost_usd_est}'::text[])::text";

    /// <summary>Holds the query of one digest over every row a late result must leave as it is.</summary>
    internal const string Digest = $"""
        SELECT md5(string_agg(line,'|' ORDER BY line)) FROM (SELECT 'r'||{RunRow} line FROM scfd.runs r UNION ALL SELECT 'w'||t::text FROM scfd.work_item t
          UNION ALL SELECT 'a'||t::text FROM scfd.step_attempts t UNION ALL SELECT 'd'||t::text FROM scfd.discoveries t
          UNION ALL SELECT 's'||t::text FROM scfd.discovery_scopes t UNION ALL SELECT 'c'||t::text FROM scfd.catalog_pages t
          UNION ALL SELECT 'h'||t::text FROM scfd.host_lane t UNION ALL SELECT 'k'||t::text FROM scfd.link_schedule t
          UNION ALL SELECT 'e'||t::text FROM scfd.schedules t UNION ALL SELECT 'p'||t::text FROM scfd.pipelines t
          UNION ALL SELECT 'l'||t::text FROM scfd.post_links t UNION ALL SELECT 'o'||t::text FROM scfd.posts t
          UNION ALL SELECT 'n'||count(*) FROM scfd.captures) stored
        """;

    private const string Active = "('queued','running','paused')";

    /// <summary>Holds the rules of any moment at which no write is under way.</summary>
    private static readonly (string Rule, string Sql)[] Always =
    [
        ("a pipeline has one active run of a kind", $"""
            SELECT pipeline_id||' '||type FROM scfd.runs WHERE status IN {Active} GROUP BY pipeline_id,type HAVING count(*)>1
            """),
        ("a run that ended keeps no open item", $"""
            SELECT DISTINCT r.id||' '||r.type||' '||r.status FROM scfd.runs r JOIN scfd.work_item w ON w.run_id=r.id
            WHERE r.status NOT IN {Active} AND w.state IN ('queued','running')
            """),
        ("a run that ended never changes, but for what a late result adds to its spending",
            $"SELECT r.id||' '||r.type||' '||r.status FROM scfd.runs r JOIN ended_runs e ON e.id=r.id WHERE e.digest<>md5({RunRow})"),
        ("a run counts what its usage rows name", """
            SELECT r.id||' requests='||r.requests||' bytes='||r.bytes||' rows='||u.requests||'+'||u.bytes FROM scfd.runs r CROSS JOIN LATERAL (SELECT
              COALESCE(sum(units) FILTER (WHERE resource='requests'),0) requests,COALESCE(sum(units) FILTER (WHERE resource='bytes'),0) bytes
              FROM scfd.resource_usage WHERE run_id=r.id) u WHERE r.requests<>u.requests OR r.bytes<>u.bytes
            """),
        ("a run has its end time once it ended", $"SELECT id||' '||status FROM scfd.runs WHERE (status IN {Active})<>(finished_at IS NULL)"),
        ("an active run has work left", $"""
            SELECT r.id||' '||r.type||' '||r.status FROM scfd.runs r WHERE r.status IN {Active}
              AND NOT EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state IN ('queued','running'))
            """),
        ("a run that met its host's refusal or its budget is over", $"""
            SELECT id||' '||type||' '||completion_reason_type FROM scfd.runs
            WHERE status IN {Active} AND completion_reason_type IN ('source_outcome','request_limit','byte_limit','time_limit')
            """),
        ("a paused run can resume", """
            SELECT r.id||' '||r.type FROM scfd.runs r WHERE r.status='paused' AND NOT (r.type IN ('capture','sweep') AND r.fetch_outcome_type='rate_limited'
              AND EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state='queued' AND w.outcome='rate_limited'))
            """),
        ("a run's status fits its counters", """
            SELECT id||' '||type||' '||status||' failed='||failed||' '||COALESCE(completion_reason_type,'-') FROM scfd.runs
            WHERE status='completed' AND failed>0 OR status='failed' AND failed=0 AND fetch_outcome_type IS DISTINCT FROM 'capability_unavailable'
               OR status='partial' AND failed=0 AND COALESCE(completion_reason_type,'exhausted') IN ('exhausted','no_items')
            """),
        ("only a running item holds a lease", """
            SELECT id||' '||state FROM scfd.work_item WHERE (state='running')<>(lease_owner IS NOT NULL) OR (state='running')<>(lease_until IS NOT NULL)
            """),
        ("an item has its end time once it ended", "SELECT id||' '||state FROM scfd.work_item WHERE (state IN ('queued','running'))<>(finished_at IS NULL)"),
        ("only a running item has an open attempt, and one", """
            SELECT w.id||' '||w.state||' open='||count(a.attempt) FROM scfd.work_item w LEFT JOIN scfd.step_attempts a ON a.work_item_id=w.id AND a.finished_at IS NULL
            GROUP BY w.id HAVING count(a.attempt)<>CASE WHEN w.state='running' THEN 1 ELSE 0 END
            """),
        ("an item counts its attempts", """
            SELECT w.id||' attempts='||w.attempts||' rows='||count(a.attempt) FROM scfd.work_item w LEFT JOIN scfd.step_attempts a ON a.work_item_id=w.id
            GROUP BY w.id HAVING w.attempts<>count(a.attempt) OR w.attempts<>COALESCE(max(a.attempt),0)
            """),
        ("an item is claimed five times at most, bar the waits for its host", """
            SELECT w.id||' attempts='||w.attempts FROM scfd.work_item w WHERE w.attempts-(SELECT count(*) FROM scfd.step_attempts a
              WHERE a.work_item_id=w.id AND (a.outcome='rate_limited' AND a.http_status IS NULL OR a.outcome='fetch_timeout'))>5
            """),
        ("a done item has one good attempt and no other has any", """
            SELECT w.id||' '||w.state||' good='||count(a.attempt) FROM scfd.work_item w LEFT JOIN scfd.step_attempts a ON a.work_item_id=w.id AND a.outcome IN ('ok','gone')
            GROUP BY w.id HAVING w.state='done' AND count(a.attempt)<>1 OR count(a.attempt)>1
            """),
        ("failed counts the items that failed or were refused", """
            SELECT r.id||' '||r.type||' failed='||r.failed||' items='||c.failed||'+'||c.blocked FROM scfd.runs r CROSS JOIN LATERAL (SELECT
              count(*) FILTER (WHERE state='failed') failed,count(*) FILTER (WHERE state='blocked') blocked FROM scfd.work_item WHERE run_id=r.id) c
            WHERE r.failed NOT BETWEEN c.failed AND c.failed+c.blocked
            """),
        ("captured counts the captures the run saved", """
            SELECT r.id||' '||r.type||' captured='||r.captured||' rows='||c.saved FROM scfd.runs r
            CROSS JOIN LATERAL (SELECT count(*) saved FROM scfd.captures WHERE run_id=r.id) c WHERE r.captured<>c.saved
            """),
        // A usage row whose id does not name its time is a late result's: nothing planned that request in the run's budget.
        ("a run stays within its frozen budgets, bar what its late results spent", """
            SELECT r.id||' '||r.type||' items='||r.captured+r.unchanged||' requests='||r.requests||' pages='||c.pages FROM scfd.runs r
            CROSS JOIN LATERAL (SELECT r.frozen->'pipeline'->'limits' limits) f CROSS JOIN LATERAL (SELECT count(*) pages FROM scfd.work_item w
              WHERE w.run_id=r.id AND (w.step='enumerate' OR r.type='capture' AND w.step='detail')) c CROSS JOIN LATERAL (SELECT COALESCE(sum(units),0) requests
              FROM scfd.resource_usage u WHERE u.run_id=r.id AND u.resource='requests' AND uuid_extract_timestamp(u.id) IS DISTINCT FROM date_trunc('milliseconds',u.at)) late
            WHERE r.type<>'post_preview_capture' AND r.captured+r.unchanged>COALESCE((limits->>'maxItems')::int,2000)
               OR r.requests-late.requests>COALESCE((limits->>'maxRequests')::int,5000) OR c.pages>(limits->>'maxPages')::int
            """),
        ("what an operator stopped stays stopped", """
            SELECT name FROM (SELECT 'pipeline '||id name,status='active' is_on FROM scfd.pipelines
              UNION ALL SELECT 'source '||content_source_id,status='active' FROM scfd.content_source_settings
              UNION ALL SELECT 'schedule '||pipeline_id||' '||type,is_enabled FROM scfd.schedules) switches WHERE is_on AND name=ANY(@stopped)
            """),
        ("a schedule marked off by an operator is off", "SELECT pipeline_id||' '||type FROM scfd.schedules WHERE turned_off_at IS NOT NULL AND is_enabled"),
        ("a pipeline that was turned off for its failures collects nothing", """
            SELECT p.id||' '||s.type FROM scfd.pipelines p JOIN scfd.schedules s ON s.pipeline_id=p.id
            WHERE p.auto_off_at IS NOT NULL AND s.is_enabled AND s.mode_type<>'manual' AND s.stage_options->>'isDisabled' IS DISTINCT FROM 'true'
            """),
        ("a captured listing names its link", "SELECT id||' '||url FROM scfd.discoveries WHERE detail_state='captured' AND link_id IS NULL"),
        ("only a listing out of attempts is parked", $"""
            SELECT id||' '||detail_state||' attempts='||detail_attempts FROM scfd.discoveries
            WHERE next_detail_at='infinity' AND NOT (detail_state='failed' AND detail_attempts>={PostgresDiscoveryRepository.DetailAttemptLimit})
            """),
        ("a listing an active run reserved is open there", $"""
            SELECT d.id||' run='||r.id FROM scfd.discoveries d JOIN scfd.runs r ON r.id=d.reserved_run_id AND r.status IN {Active}
            WHERE NOT EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state IN ('queued','running') AND w.payload->>'discoveryId'=d.id::text)
            """),
        ("an open catalog page is queued in the active walk", $"""
            SELECT c.pipeline_id||' '||c.target FROM scfd.catalog_pages c JOIN scfd.runs r ON r.pipeline_id=c.pipeline_id AND r.type='post_preview_capture' AND r.status IN {Active}
            WHERE c.completed_at IS NULL AND NOT EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.target=c.target)
            """),
        ("a lane outside the parallel runs has one running item", """
            SELECT w.host_key||' '||w.lane||' x'||count(*) FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
            WHERE w.state='running' AND w.lease_until>@now AND COALESCE((r.frozen->'stage'->>'parallel')::int,1)<=1 GROUP BY w.host_key,w.lane HAVING count(*)>1
            """),
        ("a parallel run holds its number of items at most", """
            SELECT r.id||' x'||count(*) FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id WHERE w.state='running' AND w.lease_until>@now
              AND (r.frozen->'stage'->>'parallel')::int>1 GROUP BY r.id HAVING count(*)>(r.frozen->'stage'->>'parallel')::int
            """),
    ];

    /// <summary>Holds the rules of the moment <c>@now</c> right after one write, while nothing else writes.</summary>
    private static readonly (string Rule, string Sql)[] AfterOneWrite =
    [
        ("a claim takes work of an open lane and an active pipeline", """
            SELECT w.id||' '||w.step||' '||w.target||' lane until '||COALESCE(l.paused_until::text,'-')||' pipeline '||p.status FROM scfd.step_attempts a
            JOIN scfd.work_item w ON w.id=a.work_item_id JOIN scfd.pipelines p ON p.id=w.pipeline_id JOIN scfd.host_lane l ON l.host_key=w.host_key AND l.lane=w.lane
            WHERE a.started_at=@now AND a.finished_at IS NULL AND (l.paused_until>@now OR p.status<>'active')
            """),
        ("a refusal pauses its lane", """
            SELECT w.id||' '||a.outcome||' '||l.lane FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id
            JOIN scfd.host_lane l ON l.host_key=w.host_key AND l.lane=w.lane
            WHERE a.finished_at=@now AND a.outcome IN ('challenge','waiting_room','blocked','rate_limited','restricted','login_required')
              AND NOT COALESCE(l.paused_until>@now AND l.consecutive_failures>0,false)
            """),
        ("a failure that names a wait pauses its lane that long", """
            SELECT w.id||' '||a.outcome||' '||l.lane FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id
            JOIN scfd.host_lane l ON l.host_key=w.host_key AND l.lane=w.lane
            WHERE a.finished_at=@now AND a.outcome IN ('robots_disallowed','http_error','network_error') AND a.retry_at>@now
              AND NOT COALESCE(l.paused_until>=a.retry_at AND l.consecutive_failures>0,false)
            """),
        ("a run is queued for an active pipeline of an active source", """
            SELECT r.id||' '||r.type FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id JOIN scfd.content_source_settings s ON s.content_source_id=p.content_source_id
            WHERE r.queued_at=@now AND (p.status<>'active' OR s.status<>'active')
            """),
    ];

    /// <summary>Builds the query of every broken rule with its row; it also remembers each run as it ended.</summary>
    /// <param name="isAfterOneWrite">Whether nothing wrote since the one write at <c>@now</c>.</param>
    internal static string Broken(bool isAfterOneWrite)
    {
        return "SELECT ARRAY(" + string.Join("\nUNION ALL ",
            (isAfterOneWrite ? [.. Always, .. AfterOneWrite] : Always).Select(rule => $"SELECT '{rule.Rule.Replace("'", "''", StringComparison.Ordinal)}: '||line FROM ({rule.Sql}) broken(line)"))
            + $"); INSERT INTO ended_runs SELECT id,md5({RunRow}) FROM scfd.runs r WHERE finished_at IS NOT NULL ON CONFLICT DO NOTHING";
    }
}
