using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Represents a post source's recent run summary.</summary>
/// <param name="LastSuccessful">The newest completed or partial details run.</param>
/// <param name="NeedingAttention">The runs that finished in the window and need attention.</param>
/// <param name="LastNeedingAttentionAt">When the newest of them finished.</param>
internal sealed record SummaryRuns(PostSourcePostFollowUpCaptureModel? LastSuccessful, int NeedingAttention, DateTimeOffset? LastNeedingAttentionAt);

/// <summary>Holds the SQL of the Sources overview read model: the runs, posts, links, subscriptions, assets, host state and revisions
/// the console's Sources area counts and lists (<c>scfd.runs</c>, <c>scfd.posts</c>, <c>scfd.post_links</c>, <c>scfd.post_tags</c>,
/// <c>scfd.subscriptions</c>, <c>scfd.source_assets</c>, <c>scfd.host_state</c>, <c>scfd.post_revisions</c>); the broker keeps the rules,
/// the registry reads and the mapping into the console's models.</summary>
internal static partial class PostgresPostSourceOverviewReadRepository
{
    /// <summary>The column of <see cref="ReadPosts"/> that tells whether the post's title or text holds the search.</summary>
    private const int SearchHitColumn = 24;

    /// <summary>The column of <see cref="ReadPosts"/> that holds the source of the duplicate reference link.</summary>
    private const int ReferencePostSourceColumn = 25;

    /// <summary>Starts a whole-source scan from the source's links: each post's first link by first seen, then id — the row
    /// the lateral join of <see cref="PostsStart"/> picks — so both starts select the same posts with the same link.</summary>
    private const string PostSourceLinksStart = """
        FROM scfd.post_links fl
        JOIN scfd.posts p ON p.id=fl.post_id
        """;

    /// <summary>Keeps the first link of each post among the source's links, for <see cref="PostSourceLinksStart"/>.</summary>
    private const string PostSourceLinksFilter = """
        AND fl.post_source_id=@source
        AND NOT EXISTS (SELECT 1 FROM scfd.post_links e WHERE e.post_id=fl.post_id
            AND e.post_source_id=fl.post_source_id AND (e.first_seen_at,e.id)<(fl.first_seen_at,fl.id))
        """;

    /// <summary>Starts from the container's posts, each with its first link of the source.</summary>
    private const string PostsStart = """
        FROM scfd.posts p
        JOIN LATERAL (
            SELECT l.id,l.url,l.locale,l.url_key FROM scfd.post_links l WHERE l.post_id=p.id AND l.post_source_id=@source
            ORDER BY l.first_seen_at,l.id LIMIT 1
        ) fl ON true
        """;

    private static readonly string ScanPostsSql = PostSourcePostsSql(PostSourceLinksStart, PostSourceLinksFilter);

    private static readonly string PostsSql = PostSourcePostsSql(PostsStart, "");

    /// <summary>Reads a source's posts. A scan of every post (no ids, no exact post, no media) starts from the source's links;
    /// a newest-first list, named posts and one exact post start from the posts. Without media the event dates, images and
    /// places are left out.</summary>
    private static NpgsqlCommand ReadPosts(NpgsqlConnection connection, NpgsqlTransaction? transaction, PostSourceModel source,
        int limit, Guid[] ids, Guid? exact, string search, DateTimeOffset asOf, bool media, bool listing) =>
        connection.Command(transaction, ids.Length == 0 && exact is null && !media ? ScanPostsSql : PostsSql,
            ("source", source.Id), ("limit", limit), ("images", PostSourceConstants.MaxPostImages),
            ("asset_prefix", $"/api/post-sources/{source.Id:D}/{PostSourceRouteConstants.Assets}/"), ("as_of", asOf),
            ("ids", ids), ("exact", exact.HasValue), ("post_id", exact ?? Guid.Empty), ("search", search), ("media", media), ("listing", listing));

    private static string PostSourcePostsSql(string start, string filter) => $$"""
            SELECT p.id,p.base->>'title',p.kind,p.status,p.revision,p.first_seen_at,p.last_updated_at,fc.pipeline_id,
                CASE WHEN @media THEN (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                    THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='start' LIMIT 1) END,
                fl.url,
                CASE WHEN @media THEN COALESCE(
                    (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                        THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='end' LIMIT 1),
                    (SELECT d->>'end' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                        THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='start' LIMIT 1)) END,
                p.base->'postedAt'->>'value',
                CASE WHEN @media THEN (SELECT ARRAY(SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url'
                        ELSE @asset_prefix || a.id::text END FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                        THEN p.base->'media' ELSE '[]'::jsonb END) WITH ORDINALITY m(value,position)
                    LEFT JOIN scfd.source_assets a ON a.post_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                    WHERE m.value->>'type'='image' AND m.value->>'url' IS NOT NULL
                    ORDER BY m.position LIMIT CASE WHEN p.kind='listing' THEN NULL ELSE @images END)) ELSE ARRAY[]::text[] END,
                coalesce(nullif(fl.locale, ''), nullif(p.base->'language'->>'code', 'und')),
                CASE WHEN @listing AND p.kind='listing' THEN COALESCE(reading.fields,p.base)::text END,
                dr.id,dr.post_id,dr.url,d.match,d.similarity,
                CASE WHEN @media AND @exact THEN ARRAY(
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
                        JOIN scfd.source_assets a ON a.post_source_id=@source AND a.kind='image' AND a.origin_url=m->>'url'
                        WHERE m->>'type'='image' AND a.file_id IS NULL AND a.outcome IS NOT NULL)
                ) ELSE ARRAY[]::text[] END,
                CASE WHEN @media THEN jsonb_path_query_first(p.base,
                    '$.location.mentions[*] ? (@.type == "venue").text') #>> '{}' END,
                CASE WHEN @media THEN jsonb_path_query_first(p.base,
                    '$.location.mentions[*] ? (@.type == "city").text') #>> '{}' END,
                CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.post_source_id=@source) END,
                (@search='' OR strpos(lower(COALESCE(NULLIF(btrim(p.base->>'title'), ''),fl.url)),lower(@search))>0
                    OR strpos(lower(COALESCE(p.base->>'text','')),lower(@search))>0),
                dr.post_source_id
            {{start}}
            LEFT JOIN scfd.link_readings reading ON ((@listing AND p.kind='listing') OR (@media AND @exact))
                AND reading.link_id=fl.id
            LEFT JOIN scfd.post_duplicates d ON d.link_id=fl.id
            LEFT JOIN scfd.post_links dr ON dr.id=d.reference_link_id
                AND dr.retired_at IS NULL AND dr.url_key<>fl.url_key
            LEFT JOIN LATERAL (
                SELECT r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.post_id=p.id AND l.post_source_id=@source
                ORDER BY c.captured_at,c.id LIMIT 1
            ) fc ON true
            WHERE p.merged_into IS NULL AND p.first_seen_at<=@as_of
                AND (NOT @exact OR p.id=@post_id)
                AND (cardinality(@ids)=0 OR p.id=ANY(@ids))
                {{filter}}
            ORDER BY p.first_seen_at DESC,p.id DESC LIMIT NULLIF(@limit,0)
            """;

    /// <summary>Turns JIT compilation off for the rest of the transaction: a list scan's estimate passes the JIT thresholds,
    /// and compiling it costs more than the scan it speeds up.</summary>
    private static Task<int> WithoutJitAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, "SET LOCAL jit = off", ct);

    internal static async Task<Dictionary<Guid, Guid>> FaviconsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var icons = new Dictionary<Guid, Guid>();
        await using var command = connection.Command(null, """
            SELECT a.post_source_id,a.id FROM scfd.source_assets a JOIN scfd.post_sources s ON s.id=a.post_source_id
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
    internal static async Task<Dictionary<Guid, PostSourceSectionRunModel>> LastRunsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var runs = new Dictionary<Guid, PostSourceSectionRunModel>();
        await using var command = connection.Command(null,
            $"SELECT DISTINCT ON (r.pipeline_id) {RunColumns} FROM scfd.runs r  ORDER BY r.pipeline_id,r.queued_at DESC,r.id DESC");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 0);
            runs[run.PipelineId] = new PostSourceSectionRunModel
            {
                RunId = run.Id, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status, ReasonType = run.ReasonType,
                NewPosts = run.Captured, Found = run.Discovered,
            };
        }

        return runs;
    }

    /// <summary>Reads each source's newest run of <paramref name="kinds"/> across its pipelines; with <paramref name="successful"/>,
    /// the newest completed or partial one (<see cref="PostSourceCollectionSelection.IsSuccessful"/>).</summary>
    internal static async Task<Dictionary<Guid, PostSourcePostFollowUpCaptureModel>> LastPostFollowUpCapturesAsync(NpgsqlConnection connection, IEnumerable<WorkType> kinds, bool successful, CancellationToken ct)
    {
        var collects = new Dictionary<Guid, PostSourcePostFollowUpCaptureModel>();
        await using var command = connection.Command(null, $"""
            SELECT DISTINCT ON (p.post_source_id) p.post_source_id,{RunColumns}
            FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE r.type=ANY(@kinds)
              AND (NOT @successful OR r.status IN ('completed','partial'))
            ORDER BY p.post_source_id,r.queued_at DESC,r.id DESC
            """, ("kinds", kinds.Select(SnakeCaseEnum<WorkType>.ToText).ToArray()), ("successful", successful));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 1);
            collects[reader.GetGuid(0)] = new PostSourcePostFollowUpCaptureModel
            {
                RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status,
                ReasonType = run.ReasonType, NewPosts = run.Captured, Found = run.Discovered,
            };
        }

        return collects;
    }

    /// <summary>Reads the sources with a queued, running or temporarily paused run.</summary>
    internal static async Task<HashSet<Guid>> ActivePostSourcesAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var sources = new HashSet<Guid>();
        await using var command = connection.Command(null, """
            SELECT DISTINCT p.post_source_id FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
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
        var start = PostSourceOverviewRules.SeriesStart(now);
        var counts = new Dictionary<Guid, Dictionary<DateOnly, int>>();
        await using var command = connection.Command(null, """
            SELECT post_source_id,CAST(first_seen_at AT TIME ZONE 'UTC' AS date),count(*)::int FROM scfd.post_links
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

    /// <summary>Counts each source's posts and attributes their first captures to collect sections.</summary>
    internal static async Task<(Dictionary<Guid, int> PostSources, Dictionary<Guid, int> Sections)> PostCountsAsync(
        NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT f.post_source_id,r.pipeline_id,count(*)::int FROM (
                SELECT DISTINCT ON (l.post_id,l.post_source_id) l.post_id,l.post_source_id,c.run_id
                FROM scfd.post_links l LEFT JOIN scfd.captures c ON c.link_id=l.id
                
                ORDER BY l.post_id,l.post_source_id,c.captured_at,c.id
            ) f
            LEFT JOIN scfd.runs r ON r.id=f.run_id
            JOIN scfd.posts p ON p.id=f.post_id AND p.merged_into IS NULL
            GROUP BY GROUPING SETS ((f.post_source_id),(r.pipeline_id))
            """);
        var sources = new Dictionary<Guid, int>();
        var sections = new Dictionary<Guid, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(0)) sources.Add(reader.GetGuid(0), reader.GetInt32(2));
            if (!reader.IsDBNull(1)) sections.Add(reader.GetGuid(1), reader.GetInt32(2));
        }

        return (sources, sections);
    }

    /// <summary>Counts each source's processed posts by the rule the processed list's unfiltered total uses: the source's
    /// non-merged posts with a completed <c>scfd.post_tags</c> row.</summary>
    internal static async Task<Dictionary<Guid, int>> ProcessedCountsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT l.post_source_id,count(DISTINCT l.post_id)::int
            FROM scfd.post_links l
            JOIN scfd.posts p ON p.id=l.post_id AND p.merged_into IS NULL
            WHERE EXISTS (SELECT 1 FROM scfd.post_tags t WHERE t.post_id=l.post_id AND t.status='done')
            GROUP BY l.post_source_id
            """);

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

    /// <summary>Holds the finished statuses as SQL literals, so the stage's last run reads them in the index's terms.</summary>
    private static readonly string FinishedSql = Literals(PostSourceSummaryRules.Finished);

    /// <summary>Holds the active statuses as SQL literals, the predicate of <c>ux_runs_active</c>.</summary>
    private static readonly string ActiveSql = Literals(PostSourceSummaryRules.Active);

    /// <summary>Holds the stages' work kinds as the store names them.</summary>
    private static readonly string[] StageKindsText = [.. PipelineStageKinds.All.Select(SnakeCaseEnum<WorkType>.ToText)];

    /// <summary>Reads each section stage's newest finished run and its active run: one indexed lookup per pipeline, stage and
    /// state, in one query; the overview asks it once for every listed source's pipelines.</summary>
    internal static async Task<Dictionary<(Guid Pipeline, WorkType Stage, bool IsActive), PostSourcePostFollowUpCaptureModel>> StageRunsAsync(
        NpgsqlConnection connection, Guid[] pipelines, CancellationToken ct)
    {
        var runs = new Dictionary<(Guid, WorkType, bool), PostSourcePostFollowUpCaptureModel>();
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

    /// <summary>Reads each section's Post FollowUp Capture backlog, queued and failed, by the stage list's own count, and its
    /// active subscriptions.</summary>
    internal static async Task<Dictionary<Guid, (long Pending, long Failed, int Subscribers)>> SectionCountsAsync(NpgsqlConnection connection,
        Guid[] pipelines, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, (long, long, int)>();
        await using var command = connection.Command(null, $"""
            SELECT p.id,backlog.pending,backlog.failed,
                (SELECT count(*)::int FROM scfd.subscriptions sub WHERE sub.pipeline_id=p.id AND sub.status='active')
            FROM unnest(@pipelines) p(id) CROSS JOIN LATERAL {PipelineStages.PostFollowUpCaptureBacklog("p.id")} backlog
            """, ("pipelines", pipelines));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = (reader.GetInt64(1), reader.GetInt64(2), reader.GetInt32(3));

        return counts;
    }

    /// <summary>Reads the source's runs that need attention in the window (<see cref="RunAttention.IsMatch"/>, as the store
    /// repeats it) and its last successful details run, the overview's <c>lastSuccessfulPostFollowUpCapture</c>.</summary>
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
            """, ("pipelines", pipelines), ("since", now.AddDays(-PostSourceSummaryRules.AttentionDays)),
            ("details", PostSourceCollectionSelection.DetailsTypes.Select(SnakeCaseEnum<WorkType>.ToText).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return new SummaryRuns(reader.IsDBNull(2) ? null : PostFollowUpCaptureOf(ReadRun(reader, 2)), reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1));
    }

    /// <summary>Reads the source's activity by UTC day over the grid's window in one query: its stage runs by the day they
    /// finished and their kind, and its links by the day they were first seen.</summary>
    internal static async Task<IReadOnlyList<PostSourceDayActivityModel>> SummaryDaysAsync(NpgsqlConnection connection, PostSourceModel source,
        Guid[] pipelines, DateTimeOffset now, CancellationToken ct)
    {
        var first = PostSourceSummaryRules.FirstDay(now);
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
            WHERE l.post_source_id=@source AND l.first_seen_at>=@from AND l.first_seen_at<@to
            GROUP BY 1
            """, ("pipelines", pipelines), ("kinds", StageKindsText), ("source", source.Id), ("from", from), ("to", from.AddDays(PostSourceSummaryRules.Days)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var day = reader.GetFieldValue<DateOnly>(0);
            var (runs, failed, newPosts) = days.TryGetValue(day, out var found) ? found : (new Dictionary<WorkType, int>(), 0, 0);
            if (!reader.IsDBNull(1) && PipelineStageKinds.StageOf(SnakeCaseEnum<WorkType>.Parse(reader.GetString(1))) is { } stage)
                runs[stage] = runs.GetValueOrDefault(stage) + reader.GetInt32(2);
            days[day] = (runs, failed + reader.GetInt32(3), newPosts + reader.GetInt32(4));
        }

        return [.. days.Select(entry => new PostSourceDayActivityModel
        {
            Day = entry.Key,
            Runs = PipelineStageKinds.All.Where(entry.Value.Runs.ContainsKey).ToDictionary(kind => kind, kind => entry.Value.Runs[kind]),
            Failed = entry.Value.Failed,
            NewPosts = entry.Value.NewPosts,
        })];
    }

    private static PostSourcePostFollowUpCaptureModel PostFollowUpCaptureOf(RunReadProjection run) => new()
    {
        RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status,
        ReasonType = run.ReasonType, NewPosts = run.Captured, Found = run.Discovered,
    };

    private static string Literals(IEnumerable<RunStatus> statuses) =>
        string.Join(",", statuses.Select(status => $"'{SnakeCaseEnum<RunStatus>.ToText(status)}'"));

    /// <summary>Selects the fields the general filter set reads for every processed post of the source, the same posts
    /// <see cref="ProcessedSql"/> selects, each with the subject type of the tags answer it picks: the done answer about the
    /// current title and text, else the newest done one. The content hash is only worked out for a post with more than one
    /// done answer, the one case where it decides.</summary>
    internal static readonly string ProcessedScanSql = $"""
        SELECT p.id,p.revision,p.first_seen_at,COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url),fl.url,p.kind,p.status,
            p.base->'postedAt'->>'value',coalesce(nullif(fl.locale,''),nullif(p.base->'language'->>'code','und')),fc.pipeline_id,
            CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                WHERE g.post_id=p.id AND g.post_source_id=@source) END,
            t.subject_type,
            (@search='' OR strpos(lower(COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url)),lower(@search))>0
                OR strpos(lower(COALESCE(p.base->>'text','')),lower(@search))>0)
        {PostSourceLinksStart}
        JOIN LATERAL (
            SELECT a.subject_type FROM (
                SELECT t.subject_type,t.content_hash,t.created_at,count(*) OVER () AS answers
                FROM scfd.post_tags t WHERE t.post_id=p.id AND t.status='done'
            ) a
            ORDER BY CASE WHEN a.answers>1 THEN a.content_hash={PostTagsContent.SqlHash("p.base")} ELSE false END DESC,a.created_at DESC
            LIMIT 1
        ) t ON true
        LEFT JOIN LATERAL (
            SELECT r.pipeline_id FROM scfd.post_links l
            JOIN scfd.captures c ON c.link_id=l.id
            LEFT JOIN scfd.runs r ON r.id=c.run_id
            WHERE l.post_id=p.id AND l.post_source_id=@source
            ORDER BY c.captured_at,c.id LIMIT 1
        ) fc ON true
        WHERE p.merged_into IS NULL
            {PostSourceLinksFilter}
        """;

    /// <summary>Selects the named posts among the source's surviving posts with a completed tags answer: the answer about
    /// the current title and text, else the newest completed one; and the extraction of
    /// the tagged type about that answer's content, newest first seen first.</summary>
    internal static readonly string ProcessedSql = $"""
        WITH candidates AS (
            SELECT p.id,p.revision,p.first_seen_at,COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url) AS title,fl.url,
                {PostTagsContent.SqlHash("p.base")} AS hash,
                p.kind,p.status,p.base->'postedAt'->>'value' AS posted_at,
                coalesce(nullif(fl.locale,''),nullif(p.base->'language'->>'code','und')) AS language,fc.pipeline_id,
                (SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url' ELSE @asset_prefix || a.id::text END
                 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array' THEN p.base->'media' ELSE '[]'::jsonb END)
                     WITH ORDINALITY m(value,position)
                 LEFT JOIN scfd.source_assets a ON a.post_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                 WHERE m.value->>'type'='image' AND m.value->>'url' IS NOT NULL ORDER BY m.position LIMIT 1) AS image_url,
                CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.post_source_id=@source) END AS gone_at
            FROM scfd.posts p
            JOIN LATERAL (
                SELECT l.url,l.locale FROM scfd.post_links l WHERE l.post_id=p.id AND l.post_source_id=@source
                ORDER BY l.first_seen_at,l.id LIMIT 1
            ) fl ON true
            LEFT JOIN LATERAL (
                SELECT r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.post_id=p.id AND l.post_source_id=@source
                ORDER BY c.captured_at,c.id LIMIT 1
            ) fc ON true
            WHERE p.merged_into IS NULL AND p.id=ANY(@ids)
        ), processed AS (
            SELECT c.*,t.status AS t_status,t.error AS t_error,t.content_hash=c.hash AS t_current,t.subject_type,
                (SELECT COALESCE(jsonb_agg(jsonb_build_object('key',d->>'node',
                        'label',COALESCE((SELECT n.label FROM scfd.taxonomy_nodes n WHERE n.key=d->>'node'),d->>'node'),
                        'isPrimary',COALESCE((d->>'primary')::boolean,false))
                    ORDER BY COALESCE((d->>'primary')::boolean,false) DESC,x.ord),'[]'::jsonb)
                 FROM jsonb_array_elements(t.domains) WITH ORDINALITY x(d,ord))::text AS t_domains,
                t.topics,t.about,t.timeframe_type,t.title_en,t.confidence,t.flags::text AS t_flags,t.model AS t_model,
                t.prompt_version AS t_prompt,t.inference_id AS t_inference,t.created_at AS t_at,t.revision AS t_revision,
                t.prompt_hash AS t_prompt_hash,
                e.use_case,e.status AS e_status,e.error AS e_error,e.role,e.answer::text AS e_answer,e.flags::text AS e_flags,
                e.model AS e_model,e.prompt_version AS e_prompt,e.inference_id AS e_inference,e.updated_at AS e_at,
                e.revision AS e_revision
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
        )
        SELECT id,revision,first_seen_at,title,url,t_status,t_error,t_current,subject_type,t_domains,
            topics,about,timeframe_type,title_en,confidence,t_flags,t_model,t_prompt,t_inference,t_at,t_revision,
            use_case,e_status,e_error,role,e_answer,e_flags,e_model,e_prompt,e_inference,e_at,e_revision,
            kind,status,posted_at,language,pipeline_id,image_url,gone_at,t_prompt_hash
        FROM processed ORDER BY first_seen_at DESC,id DESC
        """;

    /// <summary>Opens the command for the general filter set of a source's processed posts.</summary>
    internal static NpgsqlCommand ProcessedScan(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid postSourceId, string search) =>
        connection.Command(transaction, ProcessedScanSql, ("source", postSourceId), ("search", search));

    /// <summary>Opens the command that reads the named processed posts of a source in full.</summary>
    internal static NpgsqlCommand ProcessedRows(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid postSourceId, Guid[] ids) =>
        connection.Command(transaction, ProcessedSql, ("source", postSourceId), ("ids", ids), ("tagsCase", PostTagsConstants.UseCase),
            ("asset_prefix", $"/api/post-sources/{postSourceId:D}/{PostSourceRouteConstants.Assets}/"));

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
    internal static async Task<Dictionary<string, PostSourceOverviewRules.HostState>> ReadHostsAsync(NpgsqlConnection connection,
        IReadOnlyCollection<string> hosts, CancellationToken ct)
    {
        var states = new Dictionary<string, PostSourceOverviewRules.HostState>(StringComparer.Ordinal);
        await using var command = connection.Command(null, """
            SELECT h.host_key,h.min_delay_ms,h.paused_until,h.pause_reason,h.consecutive_failures,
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
            states[reader.GetString(0)] = new PostSourceOverviewRules.HostState(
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
    internal static async Task<Dictionary<Guid, PostSourceRefusalModel>> ReadRefusalsAsync(NpgsqlConnection connection,
        IReadOnlyCollection<Guid> sources, CancellationToken ct)
    {
        var refusals = new Dictionary<Guid, PostSourceRefusalModel>();
        await using var command = connection.Command(null, """
            SELECT DISTINCT ON (p.post_source_id) p.post_source_id,COALESCE(r.finished_at,r.queued_at),r.fetch_outcome_type,r.message
            FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE p.post_source_id=ANY(@sources) AND r.fetch_outcome_type=ANY(@outcomes)
            ORDER BY p.post_source_id,r.queued_at DESC,r.id DESC
            """, ("sources", sources.ToArray()),
            ("outcomes", PostSourceOverviewRules.Refusals.Select(SnakeCaseEnum<FetchOutcomeType>.ToText).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            refusals[reader.GetGuid(0)] = new PostSourceRefusalModel
            {
                At = reader.GetFieldValue<DateTimeOffset>(1),
                OutcomeType = SnakeCaseEnum<FetchOutcomeType>.Parse(reader.GetString(2)),
                Message = reader.IsDBNull(3) ? null : reader.GetString(3),
            };

        return refusals;
    }
}
