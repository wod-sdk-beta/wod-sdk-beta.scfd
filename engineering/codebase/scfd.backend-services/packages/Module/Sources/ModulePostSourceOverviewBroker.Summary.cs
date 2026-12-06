using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads one source's Overview tab summary over the source's pipelines: four queries whatever their number, plus
/// the two host-health reads the overview shares.</summary>
internal sealed partial class ModulePostSourceOverviewBroker
{
    /// <summary>Holds the finished statuses as SQL literals, so the stage's last run reads them in the index's terms.</summary>
    private static readonly string FinishedSql = Literals(PostSourceSummaryRules.Finished);

    /// <summary>Holds the active statuses as SQL literals, the predicate of <c>ux_runs_active</c>.</summary>
    private static readonly string ActiveSql = Literals(PostSourceSummaryRules.Active);

    /// <summary>Holds the stages' work kinds as the store names them.</summary>
    private static readonly string[] StageKindsText = [.. PipelineStageKinds.All.Select(SnakeCaseEnum<WorkKind>.ToText)];

    /// <inheritdoc />
    public async Task<Result<PostSourceSummaryModel>> GetSummaryAsync(Guid postSourceId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var listed })
            return Result<PostSourceSummaryModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source));
        if (PostSourceAddress.Resolve(source, adapter?.Describe(source)) is not { } address)
            return Result<PostSourceSummaryModel>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        var descriptor = PipelineStages.Describe(adapter, source);
        // Pipelines list oldest first, the overview's section order.
        var pipelines = listed.Where(pipeline => pipeline.PostSourceId == source.Id).ToList();
        Guid[] ids = [.. pipelines.Select(pipeline => pipeline.Id)];
        var now = time.GetUtcNow();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var stageRuns = await StageRunsAsync(connection, ids, cancellationToken);
        var counts = await SectionCountsAsync(connection, ids, cancellationToken);
        var runs = await SummaryRunsAsync(connection, ids, now, cancellationToken);
        var days = await SummaryDaysAsync(connection, source, ids, now, cancellationToken);
        var hosts = await PostSourceHealthSql.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await PostSourceHealthSql.ReadRefusalsAsync(connection, [source.Id], cancellationToken);
        var health = PostSourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey), refusals.GetValueOrDefault(source.Id), now);

        var sections = new List<PostSourceSummarySectionModel>();
        foreach (var pipeline in pipelines)
        {
            var (pending, failed, subscribers) = counts.GetValueOrDefault(pipeline.Id);
            var stages = SectionStages(adapter, source, descriptor, pipeline, stageRuns, (pending, failed), now);

            if (stages.Count == 0)
                continue;

            var url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url;
            sections.Add(new PostSourceSummarySectionModel
            {
                PipelineId = pipeline.Id, Name = pipeline.Name ?? url ?? source.Name ?? source.Handle, Url = url,
                Subscribers = subscribers, Stages = stages,
            });
        }

        return Result<PostSourceSummaryModel>.Ok(new PostSourceSummaryModel
        {
            PostSourceId = source.Id,
            Sections = sections,
            Attention = PostSourceSummaryRules.Attention(sections, health, runs.LastSuccessful, runs.NeedingAttention, runs.LastNeedingAttentionAt, now),
            Days = days,
        });
    }

    /// <summary>Builds a section's available stages from <see cref="StageRunsAsync"/>'s runs, in the console order. The
    /// summary's sections and the overview's state share it, so a failed stage means the same in both.</summary>
    /// <param name="adapter">The adapter serving the source, or null.</param>
    /// <param name="source">The section's source.</param>
    /// <param name="descriptor">The adapter's descriptor (<see cref="PipelineStages.Describe"/>).</param>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stageRuns">Each stage's newest finished and active run.</param>
    /// <param name="backlog">The section's Post FollowUp Capture backlog, queued and failed; none where only the stage's state matters.</param>
    /// <param name="now">The clock's time.</param>
    private static List<PostSourceStageSummaryModel> SectionStages(ISourceAdapter? adapter, PostSourceModel source, AdapterDescriptor descriptor,
        PipelineModel pipeline, IReadOnlyDictionary<(Guid Pipeline, WorkKind Stage, bool IsActive), PostSourcePostFollowUpCaptureModel> stageRuns,
        (long Pending, long Failed)? backlog, DateTimeOffset now)
    {
        var catalog = RunPlanner.DiscoverySection(adapter, source, pipeline.Scope);

        return [.. PipelineStageKinds.All
            .Where(kind => PipelineStages.IsAvailable(pipeline, source, descriptor, catalog, kind) && !PostSourceSummaryRules.IsDisabled(pipeline, kind))
            .Select(kind => PostSourceSummaryRules.Stage(pipeline, kind, stageRuns.GetValueOrDefault((pipeline.Id, kind, false)),
                stageRuns.GetValueOrDefault((pipeline.Id, kind, true)), backlog?.Pending, backlog?.Failed, now))];
    }

    /// <summary>Reads each section stage's newest finished run and its active run: one indexed lookup per pipeline, stage and
    /// state, in one query; the overview asks it once for every listed source's pipelines.</summary>
    private static async Task<Dictionary<(Guid Pipeline, WorkKind Stage, bool IsActive), PostSourcePostFollowUpCaptureModel>> StageRunsAsync(
        NpgsqlConnection connection, Guid[] pipelines, CancellationToken ct)
    {
        var runs = new Dictionary<(Guid, WorkKind, bool), PostSourcePostFollowUpCaptureModel>();
        await using var command = PostSql.Command(connection, null, $"""
            SELECT r.active,{RunColumns}
            FROM unnest(@pipelines) p(id) CROSS JOIN unnest(@kinds) k(kind)
            CROSS JOIN LATERAL (
                (SELECT false AS active,x.* FROM scfd.runs x WHERE x.pipeline_id=p.id AND x.kind=k.kind AND x.status IN ({FinishedSql})
                 ORDER BY x.queued_at DESC,x.id DESC LIMIT 1)
                UNION ALL
                (SELECT true,x.* FROM scfd.runs x WHERE x.pipeline_id=p.id AND x.kind=k.kind AND x.status IN ({ActiveSql})
                 ORDER BY x.queued_at DESC,x.id DESC LIMIT 1)
            ) r
            """, ("pipelines", pipelines), ("kinds", StageKindsText));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 1);
            if (PipelineStageKinds.StageOf(run.Kind) is { } stage)
                runs[(run.PipelineId, stage, reader.GetBoolean(0))] = PostFollowUpCaptureOf(run);
        }

        return runs;
    }

    /// <summary>Reads each section's Post FollowUp Capture backlog, queued and failed, by the stage list's own count, and its
    /// active subscriptions.</summary>
    private static async Task<Dictionary<Guid, (long Pending, long Failed, int Subscribers)>> SectionCountsAsync(NpgsqlConnection connection,
        Guid[] pipelines, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, (long, long, int)>();
        await using var command = PostSql.Command(connection, null, $"""
            SELECT p.id,backlog.pending,backlog.failed,
                (SELECT count(*)::int FROM scfd.subscriptions sub WHERE sub.pipeline_id=p.id AND sub.state='active')
            FROM unnest(@pipelines) p(id) CROSS JOIN LATERAL {PipelineStages.PostFollowUpCaptureBacklog("p.id")} backlog
            """, ("pipelines", pipelines));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = (reader.GetInt64(1), reader.GetInt64(2), reader.GetInt32(3));

        return counts;
    }

    /// <summary>Reads the source's runs that need attention in the window (<see cref="RunAttention.IsMatch"/>, as the store
    /// repeats it) and its last successful details run, the overview's <c>lastSuccessfulPostFollowUpCapture</c>.</summary>
    private static async Task<SummaryRuns> SummaryRunsAsync(NpgsqlConnection connection, Guid[] pipelines, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = PostSql.Command(connection, null, $"""
            SELECT a.n,a.at,{RunColumns}
            FROM (SELECT count(*)::int AS n,max(finished_at) AS at FROM scfd.runs
                  WHERE pipeline_id=ANY(@pipelines) AND finished_at>=@since AND {EngineSql.RunNeedsAttention}) a
            LEFT JOIN LATERAL (
                SELECT x.* FROM scfd.runs x
                WHERE x.pipeline_id=ANY(@pipelines) AND x.kind=ANY(@details) AND x.status IN ('completed','partial')
                ORDER BY x.queued_at DESC,x.id DESC LIMIT 1
            ) r ON true
            """, ("pipelines", pipelines), ("since", now.AddDays(-PostSourceSummaryRules.AttentionDays)),
            ("details", PostSourceCollectionSelection.DetailsKinds.Select(SnakeCaseEnum<WorkKind>.ToText).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return new SummaryRuns(reader.IsDBNull(2) ? null : PostFollowUpCaptureOf(ReadRun(reader, 2)), reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1));
    }

    /// <summary>Reads the source's activity by UTC day over the grid's window in one query: its stage runs by the day they
    /// finished and their kind, and its links by the day they were first seen.</summary>
    private static async Task<IReadOnlyList<PostSourceDayActivityModel>> SummaryDaysAsync(NpgsqlConnection connection, PostSourceModel source,
        Guid[] pipelines, DateTimeOffset now, CancellationToken ct)
    {
        var first = PostSourceSummaryRules.FirstDay(now);
        var from = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var days = new SortedDictionary<DateOnly, (Dictionary<WorkKind, int> Runs, int Failed, int NewPosts)>();
        await using var command = PostSql.Command(connection, null, $"""
            SELECT CAST(r.finished_at AT TIME ZONE 'UTC' AS date),r.kind,count(*)::int,(count(*) FILTER (WHERE r.status='failed'))::int,0
            FROM scfd.runs r
            WHERE r.pipeline_id=ANY(@pipelines) AND r.finished_at>=@from AND r.finished_at<@to AND r.kind=ANY(@kinds)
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
            var (runs, failed, newPosts) = days.TryGetValue(day, out var found) ? found : (new Dictionary<WorkKind, int>(), 0, 0);
            if (!reader.IsDBNull(1) && PipelineStageKinds.StageOf(SnakeCaseEnum<WorkKind>.Parse(reader.GetString(1))) is { } stage)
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

    private static PostSourcePostFollowUpCaptureModel PostFollowUpCaptureOf(RunRow run) => new()
    {
        RunId = run.Id, PipelineId = run.PipelineId, Kind = run.Kind, Trigger = run.Trigger, At = run.At, Status = run.Status,
        Reason = run.Reason, NewPosts = run.Captured, Found = run.Discovered,
    };

    private static string Literals(IEnumerable<RunStatus> statuses) =>
        string.Join(",", statuses.Select(status => $"'{SnakeCaseEnum<RunStatus>.ToText(status)}'"));

    /// <summary>Holds the source-level run reads of the summary.</summary>
    /// <param name="LastSuccessful">The newest completed or partial details run.</param>
    /// <param name="NeedingAttention">The runs that finished in the window and need attention.</param>
    /// <param name="LastNeedingAttentionAt">When the newest of them finished.</param>
    private sealed record SummaryRuns(PostSourcePostFollowUpCaptureModel? LastSuccessful, int NeedingAttention, DateTimeOffset? LastNeedingAttentionAt);
}
