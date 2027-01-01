using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Accesses the sources overview; its broker keeps the rules and the mapping.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    /// <summary>Scans the source's posts from their first links; only a search the title misses opens a document.</summary>
    /// <param name="type">The column the type facet counts.</param>
    /// <param name="join">The join that column needs, or empty.</param>
    /// <param name="filter">One more condition on the post, or empty.</param>
    private static string BuildScanSql(
        string type,
        string join,
        string filter)
    {
        return
            $"""
            SELECT p.id,p.first_seen_at,fl.url,p.posted_at_text,coalesce(nullif(p.primary_locale,'und'),nullif(fl.locale,'')),fc.pipeline_id,
                CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.content_source_id=@source) END,
                (@search='' OR strpos(lower(COALESCE(NULLIF(btrim(p.title),''),fl.url)),lower(@search))>0
                    OR strpos(lower(COALESCE(p.base->>'text','')),lower(@search))>0),
                {type},p.status='gone'
            FROM scfd.post_links fl
            JOIN scfd.posts p ON p.id=fl.post_id
            {join}
            -- Each post's first capture, read in one pass of the captures instead of one search per post.
            LEFT JOIN (
                SELECT DISTINCT ON (l.post_id) l.post_id,r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.content_source_id=@source
                ORDER BY l.post_id,c.captured_at,c.id
            ) fc ON fc.post_id=p.id
            WHERE p.merged_into IS NULL AND fl.content_source_id=@source {filter}
                AND NOT EXISTS (SELECT 1 FROM scfd.post_links e WHERE e.post_id=fl.post_id
                    AND e.content_source_id=fl.content_source_id AND (e.first_seen_at,e.id)<(fl.first_seen_at,fl.id))
            """;
    }

    /// <summary>Turns JIT off for the transaction; compiling a list scan costs more than the scan.</summary>
    private static Task<int> DisableJitAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, "SET LOCAL jit = off", ct);
    }

    internal static async Task<Dictionary<Guid, Guid>> ReadFaviconsAsync(
        NpgsqlConnection connection,
        CancellationToken ct)
    {
        var icons = new Dictionary<Guid, Guid>();
        await using var command = connection.Command(null, """
            SELECT a.content_source_id,a.id FROM scfd.source_assets a JOIN scfd.content_source_settings s ON s.content_source_id=a.content_source_id
            WHERE a.kind='favicon' AND a.file_id IS NOT NULL
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            icons.Add(reader.GetGuid(0), reader.GetGuid(1));

        return icons;
    }

    /// <summary>Reads the stored state of hosts, with the worst of their lanes.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="hosts">The host keys.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static async Task<Dictionary<string, ContentSourceOverviewRules.HostState>> ReadHostsAsync(
        NpgsqlConnection connection,
        IReadOnlyCollection<string> hosts,
        CancellationToken ct)
    {
        var states = new Dictionary<string, ContentSourceOverviewRules.HostState>(StringComparer.Ordinal);
        await using var command = connection.Command(null, """
            SELECT h.host_key,h.min_delay_ms,GREATEST(h.paused_until,h.retry_after_until),h.pause_reason,h.consecutive_failures,
                l.paused_until,l.reason,COALESCE(l.failures,0)
            FROM scfd.host_state h
            LEFT JOIN LATERAL (
                SELECT max(paused_until) AS paused_until,max(consecutive_failures) AS failures,
                    (array_agg(last_challenge_type ORDER BY paused_until DESC NULLS LAST))[1] AS reason
                FROM scfd.host_lane WHERE host_key=h.host_key
            ) l ON true
            WHERE h.host_key=ANY(@hosts)
            """, ("hosts", hosts.ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            states[reader.GetString(0)] = new ContentSourceOverviewRules.HostState(
                reader.GetInt32(1),
                reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetInt32(7));

        return states;
    }

    /// <summary>Reads each source's newest run whose fetch outcome is a refusal or a challenge.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="sources">The sources.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static async Task<Dictionary<Guid, ContentSourceRefusalModel>> ReadRefusalsAsync(
        NpgsqlConnection connection,
        IReadOnlyCollection<Guid> sources,
        CancellationToken ct)
    {
        var refusals = new Dictionary<Guid, ContentSourceRefusalModel>();
        await using var command = connection.Command(null, """
            SELECT DISTINCT ON (p.content_source_id) p.content_source_id,COALESCE(r.finished_at,r.queued_at),r.fetch_outcome_type,r.message
            FROM scfd.pipelines p CROSS JOIN LATERAL (
                SELECT x.* FROM scfd.runs x WHERE x.pipeline_id=p.id AND x.fetch_outcome_type=ANY(@outcomes)
                ORDER BY x.queued_at DESC,x.id DESC LIMIT 1
            ) r
            WHERE p.content_source_id=ANY(@sources)
            ORDER BY p.content_source_id,r.queued_at DESC,r.id DESC
            """, ("sources", sources.ToArray()),
            ("outcomes", ContentSourceOverviewRules.Refusals.Select(SnakeCaseEnum<FetchOutcomeType>.ToText).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            refusals[reader.GetGuid(0)] = new ContentSourceRefusalModel
            {
                At = reader.GetFieldValue<DateTimeOffset>(1),
                OutcomeType = SnakeCaseEnum<FetchOutcomeType>.Parse(reader.GetString(2)),
                Message = reader.IsDBNull(3) ? null : reader.GetString(3),
            };

        return refusals;
    }
}
