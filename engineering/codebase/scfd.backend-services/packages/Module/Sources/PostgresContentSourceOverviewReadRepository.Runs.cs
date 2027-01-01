using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Represents a content source's recent run summary.</summary>
/// <param name="LastSuccessful">The newest completed or partial details run.</param>
/// <param name="NeedingAttention">The runs that finished in the window and need attention.</param>
/// <param name="LastNeedingAttentionAt">When the newest of them finished.</param>
internal sealed record SummaryRuns(
    ContentSourcePostFollowUpCaptureModel? LastSuccessful,
    int NeedingAttention,
    DateTimeOffset? LastNeedingAttentionAt);

/// <summary>Accesses the sources' runs: the newest of each kind, the active ones and a source's days.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    private const string RunColumns = "r.id,r.pipeline_id,r.type,r.status,COALESCE(r.finished_at,r.queued_at),r.completion_reason_type,coalesce(r.new_posts,r.captured),r.discovered,r.trigger_type";

    private static RunReadProjection ReadRun(NpgsqlDataReader reader, int offset)
    {
        return new(
            reader.GetGuid(offset), reader.GetGuid(offset + 1),
            SnakeCaseEnum<WorkType>.Parse(reader.GetString(offset + 2)),
            SnakeCaseEnum<RunStatus>.Parse(reader.GetString(offset + 3)),
            reader.GetFieldValue<DateTimeOffset>(offset + 4),
            reader.IsDBNull(offset + 5) ? null : SnakeCaseEnum<RunReasonType>.Parse(reader.GetString(offset + 5)), reader.GetInt32(offset + 6), reader.GetInt32(offset + 7),
            SnakeCaseEnum<RunTriggerType>.Parse(reader.GetString(offset + 8)));
    }

    /// <summary>Reads each pipeline's newest run of any kind.</summary>
    internal static async Task<Dictionary<Guid, ContentSourceSectionRunModel>> ReadLastRunsAsync(NpgsqlConnection connection, CancellationToken ct)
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
    internal static async Task<Dictionary<
        Guid,
        ContentSourcePostFollowUpCaptureModel
    >> ReadLastPostFollowUpCapturesAsync(
        NpgsqlConnection connection,
        IEnumerable<WorkType> kinds,
        bool successful,
        CancellationToken ct)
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
    internal static async Task<HashSet<Guid>> ReadActiveContentSourceIdsAsync(NpgsqlConnection connection, CancellationToken ct)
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

    /// <summary>Holds the finished statuses as SQL literals, in the index's terms.</summary>
    private static readonly string FinishedSql = BuildStatusLiteralsSql(ContentSourceSummaryRules.Finished);

    /// <summary>Holds the active statuses as SQL literals, the predicate of <c>ux_runs_active</c>.</summary>
    private static readonly string ActiveSql = BuildStatusLiteralsSql(ContentSourceSummaryRules.Active);

    /// <summary>Holds the stages' work kinds as the store names them.</summary>
    private static readonly string[] StageKindsText = [.. PipelineStageKinds.All.Select(SnakeCaseEnum<WorkType>.ToText)];

    /// <summary>Reads each section stage's newest finished run and its active run, in one query.</summary>
    internal static async Task<Dictionary<
        (Guid Pipeline, WorkType Stage, bool IsActive),
        ContentSourcePostFollowUpCaptureModel
    >> ReadStageRunsAsync(
        NpgsqlConnection connection,
        Guid[] pipelines,
        CancellationToken ct)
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
                runs[(run.PipelineId, stage, reader.GetBoolean(0))] = ToPostFollowUpCapture(run);
        }

        return runs;
    }

    /// <summary>Reads the source's runs needing attention in the window and its last successful details run.</summary>
    internal static async Task<SummaryRuns> ReadSummaryRunsAsync(
        NpgsqlConnection connection,
        Guid[] pipelines,
        DateTimeOffset now,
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

        return new SummaryRuns(reader.IsDBNull(2) ? null : ToPostFollowUpCapture(ReadRun(reader, 2)), reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1));
    }

    /// <summary>Reads the source's stage runs and links by UTC day over the grid's window.</summary>
    internal static async Task<IReadOnlyList<ContentSourceDayActivityModel>> ReadSummaryDaysAsync(
        NpgsqlConnection connection,
        ContentSourceModel source,
        Guid[] pipelines,
        DateTimeOffset now,
        CancellationToken ct)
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

    private static ContentSourcePostFollowUpCaptureModel ToPostFollowUpCapture(RunReadProjection run)
    {
        return new()
        {
            RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType, At = run.At, Status = run.Status,
            ReasonType = run.ReasonType, NewPosts = run.Captured, Found = run.Discovered,
        };
    }

    private static string BuildStatusLiteralsSql(IEnumerable<RunStatus> statuses)
    {
        return string.Join(",", statuses.Select(status => $"'{SnakeCaseEnum<RunStatus>.ToText(status)}'"));
    }
}
