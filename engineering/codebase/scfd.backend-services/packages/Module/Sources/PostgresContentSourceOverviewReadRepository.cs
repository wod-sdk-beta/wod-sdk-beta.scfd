using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Represents a content source's recent run summary.</summary>
/// <param name="LastSuccessful">The newest completed or partial details run.</param>
/// <param name="NeedingAttention">The runs that finished in the window and need attention.</param>
/// <param name="LastNeedingAttentionAt">When the newest of them finished.</param>
internal sealed record SummaryRuns(ContentSourcePostFollowUpCaptureModel? LastSuccessful, int NeedingAttention, DateTimeOffset? LastNeedingAttentionAt);

/// <summary>Holds the SQL of the Sources overview read model; the broker keeps the rules and the mapping.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    /// <summary>The column of <see cref="PostsSql"/> that holds the source of the duplicate reference link.</summary>
    private const int ReferenceContentSourceColumn = 24;

    /// <summary>Selects what the filter set reads of every post of a source, or of the exact one.</summary>
    internal static readonly string PostsScanSql = ScanSql("p.kind", "", "AND (CAST(@post_id AS uuid) IS NULL OR p.id=@post_id)");

    /// <summary>Selects the filter set's fields for the posts <see cref="ProcessedSql"/> selects.</summary>
    internal static readonly string ProcessedScanSql = """
        -- The tags answers of the source's posts, read once: materialized, so that no plan reads them again per post or
        -- per parallel worker. The hash breaks a tie, so both arrays keep one order.
        WITH t AS MATERIALIZED (
            SELECT a.post_id,array_agg(a.subject_type ORDER BY a.created_at DESC,a.content_hash) AS types,
                array_agg(a.content_hash ORDER BY a.created_at DESC,a.content_hash) AS hashes
            FROM (SELECT DISTINCT l.post_id FROM scfd.post_links l WHERE l.content_source_id=@source) s
            JOIN scfd.post_tags a ON a.post_id=s.post_id AND a.status='done'
            GROUP BY a.post_id
        )

        """ + ScanSql(
        // The answer about the current text, else the newest; only a post with several answers opens its document to tell.
        $"""
        CASE WHEN cardinality(t.types)=1 THEN t.types[1]
            ELSE coalesce(t.types[array_position(t.hashes,{PostTagsContent.SqlHash("p.base")})],t.types[1]) END
        """, "JOIN t ON t.post_id=p.id", "");

    /// <summary>Scans the source's posts from their first links; only a search the title misses opens a document.</summary>
    /// <param name="type">The column the type facet counts.</param>
    /// <param name="join">The join that column needs, or empty.</param>
    /// <param name="filter">One more condition on the post, or empty.</param>
    private static string ScanSql(string type, string join, string filter) => $"""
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

    /// <summary>Opens the command that reads the named posts of a source in full.</summary>
    private static NpgsqlCommand ReadPosts(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid contentSourceId, Guid[] ids, bool isExact) =>
        connection.Command(transaction, PostsSql, ("source", contentSourceId), ("ids", ids), ("exact", isExact),
            ("images", PostQueryConstants.MaxPostImages),
            ("asset_prefix", $"/api/content-sources/{contentSourceId:D}/{ContentSourceRouteConstants.Assets}/"));

    /// <summary>Selects the named posts in full, each with its first link of the source, newest first.</summary>
    private const string PostsSql = """
        SELECT p.id,p.base->>'title',p.kind,p.status,p.revision,p.first_seen_at,p.last_updated_at,fc.pipeline_id,
            (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='start' LIMIT 1),
            fl.url,
            COALESCE(
                (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                    THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='end' LIMIT 1),
                (SELECT d->>'end' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                    THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='start' LIMIT 1)),
            p.base->'postedAt'->>'value',
            ARRAY(SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url'
                    ELSE @asset_prefix || a.id::text END FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                    THEN p.base->'media' ELSE '[]'::jsonb END) WITH ORDINALITY m(value,position)
                LEFT JOIN scfd.source_assets a ON a.content_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                WHERE m.value->>'type'='image' AND m.value->>'url' IS NOT NULL
                ORDER BY m.position LIMIT CASE WHEN p.kind='listing' THEN NULL ELSE @images END),
            coalesce(nullif(p.base->'language'->>'code','und'),nullif(fl.locale,'')),
            CASE WHEN p.kind='listing' THEN COALESCE(reading.fields,p.base)::text END,
            dr.id,dr.post_id,dr.url,d.match,d.similarity,
            CASE WHEN @exact THEN ARRAY(
                SELECT f.flag
                FROM jsonb_array_elements_text(
                    CASE WHEN jsonb_typeof(reading.fields->'flags')='array' THEN reading.fields->'flags'
                         WHEN jsonb_typeof(p.base->'flags')='array' THEN p.base->'flags'
                         ELSE '[]'::jsonb END) f(flag)
                WHERE f.flag IN ('source_warning:photos_not_extracted','source_warning:photos_incomplete')
                   OR (f.flag='source_warning:phone_reveal_required' AND NOT EXISTS (
                       SELECT 1 FROM jsonb_array_elements(
                           CASE WHEN jsonb_typeof(reading.contacts)='array' THEN reading.contacts
                                WHEN jsonb_typeof(p.base->'contacts')='array' THEN p.base->'contacts'
                                ELSE '[]'::jsonb END) contact WHERE contact->>'type'='phone'))
                UNION ALL
                SELECT 'photo_copy_failed'
                WHERE EXISTS (
                    SELECT 1 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                        THEN p.base->'media' ELSE '[]'::jsonb END) m
                    JOIN scfd.source_assets a ON a.content_source_id=@source AND a.kind='image' AND a.origin_url=m->>'url'
                    WHERE m->>'type'='image' AND a.file_id IS NULL AND a.outcome IS NOT NULL)
            ) ELSE ARRAY[]::text[] END,
            jsonb_path_query_first(p.base,'$.location.mentions[*] ? (@.type == "venue").text') #>> '{}',
            jsonb_path_query_first(p.base,'$.location.mentions[*] ? (@.type == "city").text') #>> '{}',
            CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                WHERE g.post_id=p.id AND g.content_source_id=@source) END,
            dr.content_source_id
        FROM scfd.posts p
        JOIN LATERAL (
            SELECT l.id,l.url,l.locale,l.url_key FROM scfd.post_links l WHERE l.post_id=p.id AND l.content_source_id=@source
            ORDER BY l.first_seen_at,l.id LIMIT 1
        ) fl ON true
        LEFT JOIN scfd.link_readings reading ON (p.kind='listing' OR @exact) AND reading.link_id=fl.id
        LEFT JOIN scfd.post_duplicates d ON d.link_id=fl.id
        LEFT JOIN scfd.post_links dr ON dr.id=d.reference_link_id
            AND dr.retired_at IS NULL AND dr.url_key<>fl.url_key
        -- Each post's first capture, read in one pass of the captures instead of one search per post.
        LEFT JOIN (
            SELECT DISTINCT ON (l.post_id) l.post_id,r.pipeline_id FROM scfd.post_links l
            JOIN scfd.captures c ON c.link_id=l.id
            LEFT JOIN scfd.runs r ON r.id=c.run_id
            WHERE l.content_source_id=@source AND l.post_id=ANY(@ids)
            ORDER BY l.post_id,c.captured_at,c.id
        ) fc ON fc.post_id=p.id
        WHERE p.merged_into IS NULL AND p.id=ANY(@ids)
        ORDER BY p.first_seen_at DESC,p.id DESC
        """;

    /// <summary>Turns JIT off for the transaction; compiling a list scan costs more than the scan.</summary>
    private static Task<int> WithoutJitAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, "SET LOCAL jit = off", ct);

    internal static async Task<Dictionary<Guid, Guid>> FaviconsAsync(NpgsqlConnection connection, CancellationToken ct)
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

    private const string RunColumns = "r.id,r.pipeline_id,r.type,r.status,COALESCE(r.finished_at,r.queued_at),r.completion_reason_type,coalesce(r.new_posts,r.captured),r.discovered,r.trigger_type";

    private static RunReadProjection ReadRun(NpgsqlDataReader reader, int offset) => new(
        reader.GetGuid(offset), reader.GetGuid(offset + 1), SnakeCaseEnum<WorkType>.Parse(reader.GetString(offset + 2)),
        SnakeCaseEnum<RunStatus>.Parse(reader.GetString(offset + 3)), reader.GetFieldValue<DateTimeOffset>(offset + 4),
        reader.IsDBNull(offset + 5) ? null : SnakeCaseEnum<RunReasonType>.Parse(reader.GetString(offset + 5)), reader.GetInt32(offset + 6), reader.GetInt32(offset + 7),
        SnakeCaseEnum<RunTriggerType>.Parse(reader.GetString(offset + 8)));

    /// <summary>Reads each pipeline's newest run of any kind.</summary>
    internal static async Task<Dictionary<Guid, ContentSourceSectionRunModel>> LastRunsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var runs = new Dictionary<Guid, ContentSourceSectionRunModel>();
        await using var command = connection.Command(null, $"""
            SELECT {RunColumns} FROM scfd.pipelines p CROSS JOIN LATERAL (
                SELECT x.* FROM scfd.runs x WHERE x.pipeline_id=p.id ORDER BY x.queued_at DESC,x.id DESC LIMIT 1
            ) r
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 0);
            runs[run.PipelineId] = new ContentSourceSectionRunModel
            {
                RunId = run.Id, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status, ReasonType = run.ReasonType,
                NewPosts = run.Captured, Found = run.Discovered,
            };
        }

        return runs;
    }

    /// <summary>Reads each source's newest run of the kinds, or its newest successful one when asked.</summary>
    internal static async Task<Dictionary<Guid, ContentSourcePostFollowUpCaptureModel>> LastPostFollowUpCapturesAsync(NpgsqlConnection connection, IEnumerable<WorkType> kinds, bool successful, CancellationToken ct)
    {
        var collects = new Dictionary<Guid, ContentSourcePostFollowUpCaptureModel>();
        await using var command = connection.Command(null, $"""
            SELECT DISTINCT ON (p.content_source_id) p.content_source_id,{RunColumns}
            FROM scfd.pipelines p CROSS JOIN LATERAL (
                SELECT x.* FROM scfd.runs x
                WHERE x.pipeline_id=p.id AND x.type=ANY(@kinds) AND (NOT @successful OR x.status IN ('completed','partial'))
                ORDER BY x.queued_at DESC,x.id DESC LIMIT 1
            ) r
            ORDER BY p.content_source_id,r.queued_at DESC,r.id DESC
            """, ("kinds", kinds.Select(SnakeCaseEnum<WorkType>.ToText).ToArray()), ("successful", successful));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 1);
            collects[reader.GetGuid(0)] = new ContentSourcePostFollowUpCaptureModel
            {
                RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status,
                ReasonType = run.ReasonType, NewPosts = run.Captured, Found = run.Discovered,
            };
        }

        return collects;
    }

    /// <summary>Reads the sources with a queued, running or temporarily paused run.</summary>
    internal static async Task<HashSet<Guid>> ActiveContentSourcesAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var sources = new HashSet<Guid>();
        await using var command = connection.Command(null, """
            SELECT DISTINCT p.content_source_id FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE r.status IN ('queued','running','paused')
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            sources.Add(reader.GetGuid(0));

        return sources;
    }

    /// <summary>Counts each source's links first seen per UTC day of the overview's window.</summary>
    internal static async Task<Dictionary<Guid, Dictionary<DateOnly, int>>> DailyAsync(NpgsqlConnection connection, DateTimeOffset now, CancellationToken ct)
    {
        var start = ContentSourceOverviewRules.SeriesStart(now);
        var counts = new Dictionary<Guid, Dictionary<DateOnly, int>>();
        await using var command = connection.Command(null, """
            SELECT content_source_id,CAST(first_seen_at AT TIME ZONE 'UTC' AS date),count(*)::int FROM scfd.post_links
            WHERE first_seen_at>=@from AND first_seen_at<@to
            GROUP BY 1,2
            """, ("from", start), ("to", start.AddDays(PostQueryConstants.OverviewDays)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var source = reader.GetGuid(0);
            if (!counts.TryGetValue(source, out var days))
                counts[source] = days = [];
            days[reader.GetFieldValue<DateOnly>(1)] = reader.GetInt32(2);
        }

        return counts;
    }

    /// <summary>Holds the counts of each source's posts, and of those with a finished tags answer.</summary>
    /// <remarks>A link always names a stored post, so the merged ones are all there is to leave out.</remarks>
    internal const string PostCountsSql = """
        SELECT l.content_source_id,count(*)::int,count(t.post_id)::int
        FROM (SELECT DISTINCT post_id,content_source_id FROM scfd.post_links) l
        LEFT JOIN (SELECT DISTINCT post_id FROM scfd.post_tags WHERE status='done') t ON t.post_id=l.post_id
        WHERE NOT EXISTS (SELECT 1 FROM scfd.posts p WHERE p.id=l.post_id AND p.merged_into IS NOT NULL)
        GROUP BY l.content_source_id
        """;

    /// <summary>Holds the counts of posts per pipeline that found one of their links in its source first.</summary>
    /// <remarks>Pipelines that found a post at the same moment, as an import does, are none of them first.</remarks>
    internal const string SectionPostsSql = """
        WITH shared AS MATERIALIZED (
            SELECT l.id,l.post_id,l.content_source_id
            FROM (SELECT post_id,content_source_id FROM scfd.post_links GROUP BY post_id,content_source_id HAVING count(*)>1) several
            JOIN scfd.post_links l ON l.post_id=several.post_id AND l.content_source_id=several.content_source_id
        ), apart AS MATERIALIZED (
            SELECT id FROM shared
            UNION ALL
            SELECT l.id FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id WHERE p.merged_into IS NOT NULL
        ), first AS (
            -- Nearly every post has one link in a source: its finds come from an index in this order, unsorted.
            SELECT link.pipeline_id,link.finders FROM (
                SELECT DISTINCT ON (f.link_id) f.link_id,any_value(f.pipeline_id) AS pipeline_id,count(*) AS finders
                FROM scfd.post_link_pipelines f GROUP BY f.link_id,f.first_seen_at ORDER BY f.link_id,f.first_seen_at
            ) link WHERE NOT EXISTS (SELECT 1 FROM apart WHERE apart.id=link.link_id)
            UNION ALL
            SELECT post.pipeline_id,post.finders FROM (
                SELECT DISTINCT ON (found.post_id,found.content_source_id) found.post_id,any_value(found.pipeline_id) AS pipeline_id,count(*) AS finders
                FROM (
                    SELECT s.post_id,s.content_source_id,f.pipeline_id,min(f.first_seen_at) AS at
                    FROM shared s JOIN scfd.post_link_pipelines f ON f.link_id=s.id
                    GROUP BY s.post_id,s.content_source_id,f.pipeline_id
                ) found
                GROUP BY found.post_id,found.content_source_id,found.at ORDER BY found.post_id,found.content_source_id,found.at
            ) post WHERE NOT EXISTS (SELECT 1 FROM scfd.posts p WHERE p.id=post.post_id AND p.merged_into IS NOT NULL)
        )
        SELECT pipeline_id,(count(*) FILTER (WHERE finders=1))::int FROM first GROUP BY pipeline_id
        """;

    /// <summary>Counts each source's posts, and those of them with a finished tags answer.</summary>
    internal static async Task<Dictionary<Guid, (int Posts, int Processed)>> PostCountsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, PostCountsSql);
        var counts = new Dictionary<Guid, (int, int)>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts.Add(reader.GetGuid(0), (reader.GetInt32(1), reader.GetInt32(2)));

        return counts;
    }

    /// <summary>Counts each section's posts, by the pipeline that found them first.</summary>
    internal static async Task<Dictionary<Guid, int>> SectionPostsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, SectionPostsSql);

        return await CountsAsync(command, ct);
    }

    /// <summary>Counts each pipeline's active subscriptions.</summary>
    internal static async Task<Dictionary<Guid, int>> SubscribersAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT pipeline_id,count(*)::int FROM scfd.subscriptions
            WHERE status='active' AND pipeline_id IS NOT NULL GROUP BY pipeline_id
            """);

        return await CountsAsync(command, ct);
    }

    private static async Task<Dictionary<Guid, int>> CountsAsync(NpgsqlCommand command, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = reader.GetInt32(1);

        return counts;
    }

    /// <summary>Holds the finished statuses as SQL literals, in the index's terms.</summary>
    private static readonly string FinishedSql = Literals(ContentSourceSummaryRules.Finished);

    /// <summary>Holds the active statuses as SQL literals, the predicate of <c>ux_runs_active</c>.</summary>
    private static readonly string ActiveSql = Literals(ContentSourceSummaryRules.Active);

    /// <summary>Holds the stages' work kinds as the store names them.</summary>
    private static readonly string[] StageKindsText = [.. PipelineStageKinds.All.Select(SnakeCaseEnum<WorkType>.ToText)];

    /// <summary>Reads each section stage's newest finished run and its active run, in one query.</summary>
    internal static async Task<Dictionary<(Guid Pipeline, WorkType Stage, bool IsActive), ContentSourcePostFollowUpCaptureModel>> StageRunsAsync(
        NpgsqlConnection connection, Guid[] pipelines, CancellationToken ct)
    {
        var runs = new Dictionary<(Guid, WorkType, bool), ContentSourcePostFollowUpCaptureModel>();
        await using var command = connection.Command(null, $"""
            SELECT r.active,{RunColumns}
            FROM unnest(@pipelines) p(id) CROSS JOIN unnest(@kinds) k(type)
            CROSS JOIN LATERAL (
                (SELECT false AS active,x.* FROM scfd.runs x WHERE x.pipeline_id=p.id AND x.type=k.type AND x.status IN ({FinishedSql})
                 ORDER BY x.queued_at DESC,x.id DESC LIMIT 1)
                UNION ALL
                (SELECT true,x.* FROM scfd.runs x WHERE x.pipeline_id=p.id AND x.type=k.type AND x.status IN ({ActiveSql})
                 ORDER BY x.queued_at DESC,x.id DESC LIMIT 1)
            ) r
            """, ("pipelines", pipelines), ("kinds", StageKindsText));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 1);
            if (PipelineStageKinds.StageOf(run.Type) is { } stage)
                runs[(run.PipelineId, stage, reader.GetBoolean(0))] = PostFollowUpCaptureOf(run);
        }

        return runs;
    }

    /// <summary>Reads each section's Post FollowUp Capture backlog and its active subscriptions.</summary>
    internal static async Task<Dictionary<Guid, (long Pending, long Failed, int Subscribers)>> SectionCountsAsync(NpgsqlConnection connection,
        Guid[] pipelines, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, (long, long, int)>();
        await using var command = connection.Command(null, $"""
            SELECT p.id,backlog.pending,backlog.failed,
                (SELECT count(*)::int FROM scfd.subscriptions sub WHERE sub.pipeline_id=p.id AND sub.status='active')
            FROM unnest(@pipelines) p(id) CROSS JOIN LATERAL {PostgresDiscoveryRepository.PostFollowUpCaptureBacklog("p.id")} backlog
            """, ("pipelines", pipelines));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = (reader.GetInt64(1), reader.GetInt64(2), reader.GetInt32(3));

        return counts;
    }

    /// <summary>Reads the source's runs needing attention in the window and its last successful details run.</summary>
    internal static async Task<SummaryRuns> SummaryRunsAsync(NpgsqlConnection connection, Guid[] pipelines, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, $"""
            SELECT a.n,a.at,{RunColumns}
            FROM (SELECT count(*)::int AS n,max(finished_at) AS at FROM scfd.runs
                  WHERE pipeline_id=ANY(@pipelines) AND finished_at>=@since AND {RunSqlConstants.NeedsAttention}) a
            LEFT JOIN LATERAL (
                SELECT x.* FROM scfd.runs x
                WHERE x.pipeline_id=ANY(@pipelines) AND x.type=ANY(@details) AND x.status IN ('completed','partial')
                ORDER BY x.queued_at DESC,x.id DESC LIMIT 1
            ) r ON true
            """, ("pipelines", pipelines), ("since", now.AddDays(-ContentSourceSummaryRules.AttentionDays)),
            ("details", ContentSourceCollectionSelection.DetailsTypes.Select(SnakeCaseEnum<WorkType>.ToText).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return new SummaryRuns(reader.IsDBNull(2) ? null : PostFollowUpCaptureOf(ReadRun(reader, 2)), reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1));
    }

    /// <summary>Reads the source's stage runs and links by UTC day over the grid's window.</summary>
    internal static async Task<IReadOnlyList<ContentSourceDayActivityModel>> SummaryDaysAsync(NpgsqlConnection connection, ContentSourceModel source,
        Guid[] pipelines, DateTimeOffset now, CancellationToken ct)
    {
        var first = ContentSourceSummaryRules.FirstDay(now);
        var from = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var days = new SortedDictionary<DateOnly, (Dictionary<WorkType, int> Runs, int Failed, int NewPosts)>();
        await using var command = connection.Command(null, $"""
            SELECT CAST(r.finished_at AT TIME ZONE 'UTC' AS date),r.type,count(*)::int,(count(*) FILTER (WHERE r.status='failed'))::int,0
            FROM scfd.runs r
            WHERE r.pipeline_id=ANY(@pipelines) AND r.finished_at>=@from AND r.finished_at<@to AND r.type=ANY(@kinds)
              AND r.status IN ({FinishedSql})
            GROUP BY 1,2
            UNION ALL
            SELECT CAST(l.first_seen_at AT TIME ZONE 'UTC' AS date),NULL,0,0,count(*)::int
            FROM scfd.post_links l
            WHERE l.content_source_id=@source AND l.first_seen_at>=@from AND l.first_seen_at<@to
            GROUP BY 1
            """, ("pipelines", pipelines), ("kinds", StageKindsText), ("source", source.Id), ("from", from), ("to", from.AddDays(ContentSourceSummaryRules.Days)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var day = reader.GetFieldValue<DateOnly>(0);
            var (runs, failed, newPosts) = days.TryGetValue(day, out var found) ? found : (new Dictionary<WorkType, int>(), 0, 0);
            if (!reader.IsDBNull(1) && PipelineStageKinds.StageOf(SnakeCaseEnum<WorkType>.Parse(reader.GetString(1))) is { } stage)
                runs[stage] = runs.GetValueOrDefault(stage) + reader.GetInt32(2);
            days[day] = (runs, failed + reader.GetInt32(3), newPosts + reader.GetInt32(4));
        }

        return [.. days.Select(entry => new ContentSourceDayActivityModel
        {
            Day = entry.Key,
            Runs = PipelineStageKinds.All.Where(entry.Value.Runs.ContainsKey).ToDictionary(kind => kind, kind => entry.Value.Runs[kind]),
            Failed = entry.Value.Failed,
            NewPosts = entry.Value.NewPosts,
        })];
    }

    private static ContentSourcePostFollowUpCaptureModel PostFollowUpCaptureOf(RunReadProjection run) => new()
    {
        RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status,
        ReasonType = run.ReasonType, NewPosts = run.Captured, Found = run.Discovered,
    };

    private static string Literals(IEnumerable<RunStatus> statuses) =>
        string.Join(",", statuses.Select(status => $"'{SnakeCaseEnum<RunStatus>.ToText(status)}'"));

    /// <summary>Selects the named processed posts of a source, each with its tags answer and extraction.</summary>
    internal static readonly string ProcessedSql = $"""
        WITH candidates AS (
            SELECT p.id,p.revision,p.first_seen_at,COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url) AS title,fl.url,
                {PostTagsContent.SqlHash("p.base")} AS hash,
                p.kind,p.status,p.base->'postedAt'->>'value' AS posted_at,
                coalesce(nullif(p.base->'language'->>'code','und'),nullif(fl.locale,'')) AS language,fc.pipeline_id,
                (SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url' ELSE @asset_prefix || a.id::text END
                 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array' THEN p.base->'media' ELSE '[]'::jsonb END)
                     WITH ORDINALITY m(value,position)
                 LEFT JOIN scfd.source_assets a ON a.content_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                 WHERE m.value->>'type'='image' AND m.value->>'url' IS NOT NULL ORDER BY m.position LIMIT 1) AS image_url,
                CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.content_source_id=@source) END AS gone_at
            FROM scfd.posts p
            JOIN LATERAL (
                SELECT l.url,l.locale FROM scfd.post_links l WHERE l.post_id=p.id AND l.content_source_id=@source
                ORDER BY l.first_seen_at,l.id LIMIT 1
            ) fl ON true
            LEFT JOIN LATERAL (
                SELECT r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.post_id=p.id AND l.content_source_id=@source
                ORDER BY c.captured_at,c.id LIMIT 1
            ) fc ON true
            WHERE p.merged_into IS NULL AND p.id=ANY(@ids)
        ), processed AS (
            SELECT c.*,t.status AS t_status,t.error AS t_error,t.content_hash=c.hash AS t_current,t.subject_type,
                (SELECT COALESCE(jsonb_agg(jsonb_build_object('key',d->>'node',
                        'label',COALESCE((SELECT n.label FROM scfd.taxonomy_nodes n WHERE n.key=d->>'node'),d->>'node'),
                        'texts',(SELECT jsonb_object_agg(l.language,l.label) FROM scfd.taxonomy_node_labels l WHERE l.node_key=d->>'node'),
                        'isPrimary',COALESCE((d->>'primary')::boolean,false))
                    ORDER BY COALESCE((d->>'primary')::boolean,false) DESC,x.ord),'[]'::jsonb)
                 FROM jsonb_array_elements(t.domains) WITH ORDINALITY x(d,ord))::text AS t_domains,
                t.topics,t.about,t.timeframe_type,t.title_en,t.confidence,t.flags::text AS t_flags,t.model AS t_model,
                t.prompt_version AS t_prompt,t.inference_id AS t_inference,t.created_at AS t_at,t.revision AS t_revision,
                t.prompt_hash AS t_prompt_hash,
                e.use_case,e.status AS e_status,e.error AS e_error,e.role,e.answer::text AS e_answer,e.flags::text AS e_flags,
                e.model AS e_model,e.prompt_version AS e_prompt,e.inference_id AS e_inference,e.updated_at AS e_at,
                e.revision AS e_revision,
                {PostgresPostWorkRepository.FailureColumns("tw", "t")},
                {PostgresPostWorkRepository.FailureColumns("ew", "e")}
            FROM candidates c
            JOIN LATERAL (
                SELECT * FROM scfd.post_tags t WHERE t.post_id=c.id AND t.status='done'
                ORDER BY t.content_hash=c.hash DESC,t.created_at DESC LIMIT 1
            ) t ON true
            LEFT JOIN LATERAL (
                SELECT * FROM scfd.post_extractions e WHERE e.post_id=c.id AND e.content_hash=t.content_hash
                    AND e.use_case=CASE t.subject_type WHEN 'event' THEN 'extract-event' WHEN 'listing' THEN 'extract-listing' END
                ORDER BY e.status='done' DESC,e.updated_at DESC LIMIT 1
            ) e ON true
            LEFT JOIN scfd.post_work tw ON tw.post_id=c.id AND tw.kind='{PostTagsConstants.WorkKind}'
            LEFT JOIN scfd.post_work ew ON ew.post_id=c.id AND ew.kind=e.use_case
        )
        SELECT id,revision,first_seen_at,title,url,t_status,t_error,t_current,subject_type,t_domains,
            topics,about,timeframe_type,title_en,confidence,t_flags,t_model,t_prompt,t_inference,t_at,t_revision,
            use_case,e_status,e_error,role,e_answer,e_flags,e_model,e_prompt,e_inference,e_at,e_revision,
            kind,status,posted_at,language,pipeline_id,image_url,gone_at,t_prompt_hash,
            t_parked,t_failures,e_parked,e_failures
        FROM processed ORDER BY first_seen_at DESC,id DESC
        """;

    /// <summary>Opens the command for the general filter set of a source's processed posts.</summary>
    internal static NpgsqlCommand ProcessedScan(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid contentSourceId, string search) =>
        connection.Command(transaction, ProcessedScanSql, ("source", contentSourceId), ("search", search));

    /// <summary>Opens the command that reads the named processed posts of a source in full.</summary>
    internal static NpgsqlCommand ProcessedRows(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid contentSourceId, Guid[] ids) =>
        connection.Command(transaction, ProcessedSql, ("source", contentSourceId), ("ids", ids), ("tagsCase", PostTagsConstants.UseCase),
            ("asset_prefix", $"/api/content-sources/{contentSourceId:D}/{ContentSourceRouteConstants.Assets}/"));

    /// <summary>Reads whether the post exists.</summary>
    internal static async Task<bool> PostExistsAsync(NpgsqlConnection connection, Guid postId, CancellationToken ct) =>
        await connection.ScalarAsync(null, "SELECT 1 FROM scfd.posts WHERE id=@post", ct, ("post", postId)) is not null;

    /// <summary>Reads the post's revisions, newest first.</summary>
    internal static async Task<List<PostRevisionModel>> ReadRevisionsAsync(NpgsqlConnection connection, Guid postId, CancellationToken ct)
    {
        await using var command = connection.Command(null,
            "SELECT revision,at,updated_fields FROM scfd.post_revisions WHERE post_id=@post ORDER BY revision DESC",
            ("post", postId));
        var revisions = new List<PostRevisionModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            revisions.Add(new PostRevisionModel
            {
                Revision = reader.GetInt32(0),
                At = reader.GetFieldValue<DateTimeOffset>(1),
                UpdatedFields = reader.GetFieldValue<string[]>(2),
            });

        return revisions;
    }

    /// <summary>Reads the stored state of hosts, with the worst of their lanes.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="hosts">The host keys.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static async Task<Dictionary<string, ContentSourceOverviewRules.HostState>> ReadHostsAsync(NpgsqlConnection connection,
        IReadOnlyCollection<string> hosts, CancellationToken ct)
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
    internal static async Task<Dictionary<Guid, ContentSourceRefusalModel>> ReadRefusalsAsync(NpgsqlConnection connection,
        IReadOnlyCollection<Guid> sources, CancellationToken ct)
    {
        var refusals = new Dictionary<Guid, ContentSourceRefusalModel>();
        await using var command = connection.Command(null, """
            SELECT DISTINCT ON (p.content_source_id) p.content_source_id,COALESCE(r.finished_at,r.queued_at),r.fetch_outcome_type,r.message,r.message_key,
                r.message_args::text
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
                Message = StoredSentence.Read(reader, 3, 4),
            };

        return refusals;
    }
}
