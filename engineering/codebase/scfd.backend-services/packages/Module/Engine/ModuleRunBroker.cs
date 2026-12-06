using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Implements execution control over the durable engine tables.</summary>
internal sealed class ModuleRunBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IRegistrationBroker registry,
    IEnumerable<ISourceAdapter> adapters,
    TimeProvider clock, IServiceProvider services) : IRunBroker
{
    /// <inheritdoc />
    public async Task<Result<RunModel>> StartAsync(Guid pipelineId, WorkKind kind = WorkKind.Capture, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(kind))
            return Result<RunModel>.Fail(AppErrorFactory.Validation("Unknown work kind."));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(transaction,
            AdvisoryLocks.LockScheduler, cancellationToken);

        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (await registry.GetPostSourceAsync(pipeline.PostSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<RunModel>.Fail(RegistrationErrors.PostSourceNotFound(pipeline.PostSourceId));

        Result<Guid> queued = await RunPlanner.QueueAsync(connection, transaction, pipeline, source, [.. adapters], services, kind,
            clock.GetUtcNow(), null, null, cancellationToken);

        if (queued is Result<Guid>.Failure failure)
            return Result<RunModel>.Fail(failure.Error);

        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(((Result<Guid>.Success)queued).Value, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.Command(null,
            $"SELECT {RunSqlConstants.Columns} FROM scfd.runs WHERE id=@id", ("id", runId));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? Result<RunModel>.Ok(RunMapper.ToModel(reader))
            : Result<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RunModel>>> ListAsync(Guid pipelineId, int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200)
            return Result<IReadOnlyList<RunModel>>.Fail(AppErrorFactory.Validation("Limit must be between 1 and 200."));
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success)
            return Result<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.Command(null,
            $"""
            SELECT {RunSqlConstants.Columns}
            FROM scfd.runs
            WHERE pipeline_id=@id
            ORDER BY queued_at DESC,id DESC
            LIMIT @limit
            """,
            ("id", pipelineId), ("limit", limit));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        var runs = new List<RunModel>();
        while (await reader.ReadAsync(cancellationToken))
            runs.Add(RunMapper.ToModel(reader));

        return Result<IReadOnlyList<RunModel>>.Ok(runs);
    }

    /// <summary>Holds one keyset page of a source's runs, one more than <c>@take</c> asked for so the extra row tells a next
    /// page exists. Each pipeline reads its own newest runs through <c>ix_runs_pipeline_keyset</c>, so a page costs
    /// at most <c>@take</c> rows per pipeline whatever the history's length.</summary>
    internal static readonly string PostSourceRunPageSql = PostSourceRunPage(ranged: false);

    /// <summary>Holds the same page of the runs that finished in <c>[@from, @to)</c>; either end may be null.
    /// <c>ix_runs_pipeline_finished</c> serves the range per pipeline.</summary>
    internal static readonly string PostSourceRunRangePageSql = PostSourceRunPage(ranged: true);

    /// <summary>Holds the range predicate of <see cref="PostSourceRunQuery.From"/> and <see cref="PostSourceRunQuery.To"/> on
    /// <c>finished_at</c>, the column the summary's activity grid buckets its days by; an active run has none and drops out.</summary>
    private const string RunRangeSql =
        "finished_at >= coalesce(@from::timestamptz, '-infinity'::timestamptz) AND finished_at < coalesce(@to::timestamptz, 'infinity'::timestamptz)";

    /// <summary>Counts a source's runs that finished in <c>[@from, @to)</c> under the page's pipeline and attention filters:
    /// a ranged page's total. <c>ix_runs_pipeline_finished</c> answers it, its included status and reason deciding
    /// attention.</summary>
    internal static readonly string PostSourceRunRangeCountSql = $"""
        SELECT coalesce(sum(c.n), 0)::int
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*) AS n
            FROM scfd.runs
            WHERE pipeline_id = p.id AND {RunRangeSql}
              AND (@attention::boolean IS NULL OR {RunSqlConstants.NeedsAttention} = @attention::boolean)) c
        WHERE p.post_source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        """;

    private static string PostSourceRunPage(bool ranged) => $"""
        SELECT r.*
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT {RunSqlConstants.Columns}
            FROM scfd.runs
            WHERE pipeline_id = p.id{(ranged ? " AND " + RunRangeSql : "")}
              AND (@attention::boolean IS NULL OR {RunSqlConstants.NeedsAttention} = @attention::boolean)
              AND (@queued::timestamptz IS NULL OR (queued_at, id) < (@queued::timestamptz, @after::uuid))
            ORDER BY queued_at DESC, id DESC
            LIMIT @take) r
        WHERE p.post_source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        ORDER BY r.queued_at DESC, r.id DESC
        LIMIT @take
        """;

    /// <summary>Holds the source's runs counted per pipeline over the whole history; a pipeline without runs counts zero.</summary>
    internal static readonly string PostSourceRunCountsSql = $"""
        SELECT p.id, c.total, c.attention
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*)::int AS total, (count(*) FILTER (WHERE {RunSqlConstants.NeedsAttention}))::int AS attention
            FROM scfd.runs WHERE pipeline_id = p.id) c
        WHERE p.post_source_id = @source
        ORDER BY p.id
        """;

    /// <inheritdoc />
    public async Task<Result<PostSourceRunPage>> ListByPostSourceAsync(Guid postSourceId, PostSourceRunQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success)
            return Result<PostSourceRunPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        (DateTimeOffset QueuedAt, Guid Id)? after = null;
        if (!string.IsNullOrWhiteSpace(query.PageToken))
        {
            if (!PageTokenMapper.TryDecode(query.PageToken, [typeof(DateTimeOffset), typeof(Guid)], out var keys)
                || keys[0] is not DateTimeOffset queuedAt || keys[1] is not Guid runId)
                return Result<PostSourceRunPage>.Fail(RunErrors.PageTokenInvalid());

            after = (queuedAt.ToUniversalTime(), runId);
        }

        if (RunErrors.IsRangeInvalid(query))
            return Result<PostSourceRunPage>.Fail(RunErrors.RangeInvalid());

        bool ranged = query.From is not null || query.To is not null;
        // The store takes timestamptz parameters in UTC only.
        DateTimeOffset? from = query.From?.ToUniversalTime(), to = query.To?.ToUniversalTime();
        int size = PageSizeMapper.Clamp(query.PageSize ?? PostSourceRunQuery.DefaultPageSize, PostSourceRunQuery.MaxPageSize);
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var pipelines = new List<PostSourceRunPipelineCount>();
        await using (NpgsqlCommand command = connection.Command(null, PostSourceRunCountsSql, ("source", postSourceId)))
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                pipelines.Add(new PostSourceRunPipelineCount(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt32(2)));
        }

        var runs = new List<RunModel>(size + 1);
        await using (NpgsqlCommand command = connection.Command(null, ranged ? PostSourceRunRangePageSql : PostSourceRunPageSql,
            ("source", postSourceId), ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded),
            ("queued", after?.QueuedAt), ("after", after?.Id), ("take", size + 1), ("from", from), ("to", to)))
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                runs.Add(RunMapper.ToModel(reader));
        }

        int? rangedTotal = null;
        if (ranged)
        {
            await using NpgsqlCommand command = connection.Command(null, PostSourceRunRangeCountSql, ("source", postSourceId),
                ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded), ("from", from), ("to", to));
            rangedTotal = (int)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        string? next = null;
        if (runs.Count > size)
        {
            runs.RemoveAt(size);
            next = PageTokenMapper.Encode([runs[^1].QueuedAtUtc, runs[^1].Id]);
        }

        var counts = PostSourceRunCounts.Of(pipelines);

        return Result<PostSourceRunPage>.Ok(new PostSourceRunPage(runs, size, next,
            rangedTotal ?? counts.Matching(query.PipelineId, query.IsAttentionNeeded), counts));
    }

    /// <inheritdoc />
    public async Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.runs SET status='cancelled',is_cancellation_requested=true,finished_at=@now,completion_reason='cancelled'
            WHERE id=@id AND status IN ('queued','running','paused');
            UPDATE scfd.work_item SET state='blocked',lease_owner=NULL,lease_until=NULL,finished_at=@now,last_error='Run cancelled'
            WHERE run_id=@id AND state IN ('queued','running');
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='cancelled',message='Run cancelled'
            WHERE run_id=@id AND finished_at IS NULL
            """, cancellationToken, ("id", runId), ("now", clock.GetUtcNow()));
        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(runId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> SetPausedAsync(Guid pipelineId, bool isPaused, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        // A resume of a section whose source the instance turned off is refused, as a manual run is.
        if (!isPaused && await registry.GetPostSourceAsync(pipeline.PostSourceId, cancellationToken) is Result<PostSourceModel>.Success { Value.IsTurnedOn: false })
            return Result<PipelineModel>.Fail(PostSourceCatalogConstants.TurnedOff());

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        int changed = await connection.ExecuteAsync(null,
            $"""
            UPDATE scfd.pipelines p SET state=@state,pause_reason=@reason,state_since=@now
            FROM scfd.post_sources s WHERE p.id=@id AND s.id=p.post_source_id
              AND (p.state='active' OR (p.state='paused' AND p.pause_reason='operator'))
              AND (@paused OR (s.permission IN ('open','granted') AND s.state='active' AND NOT {CatalogGate.PostSourceOff}))
            """, cancellationToken, ("id", pipelineId), ("paused", isPaused), ("state", isPaused ? "paused" : "active"),
            ("reason", isPaused ? "operator" : null), ("now", clock.GetUtcNow()));

        if (changed == 0)
            return Result<PipelineModel>.Fail(AppErrorFactory.Conflict("The pipeline cannot change state with its current source permission."));

        return await registry.GetPipelineAsync(pipelineId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.Command(null,
            """
            SELECT l.host_key,l.lane,l.paused_until,l.consecutive_failures,l.last_challenge_kind,
              count(*) FILTER(WHERE w.state='queued')::int,count(*) FILTER(WHERE w.state='running')::int
            FROM scfd.host_lane l JOIN scfd.work_item w ON w.host_key=l.host_key AND w.lane=l.lane
             GROUP BY l.host_key,l.lane ORDER BY l.host_key,l.lane
            """);
        var hosts = new List<HostHealthModel>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            hosts.Add(new HostHealthModel
            {
                HostKey = reader.GetString(0), Lane = reader.GetString(1),
                PausedUntilUtc = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                ConsecutiveFailures = reader.GetInt32(3), LastChallengeKind = reader.IsDBNull(4) ? null : Enum.Parse<ChallengeKind>(reader.GetString(4)),
                Queued = reader.GetInt32(5), Running = reader.GetInt32(6),
            });

        return Result<IReadOnlyList<HostHealthModel>>.Ok(hosts);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceHealthModel>> SetReadingPaceAsync(Guid postSourceId, int minDelayMs, CancellationToken cancellationToken = default)
    {
        if (minDelayMs is < PostSourceConstants.MinReadingDelayMs or > PostSourceConstants.MaxReadingDelayMs)
            return Result<PostSourceHealthModel>.Fail(AppErrorFactory.Validation(
                $"The reading pace must be {PostSourceConstants.MinReadingDelayMs}–{PostSourceConstants.MaxReadingDelayMs} ms."));
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<PostSourceHealthModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var descriptor = adapters.LastOrDefault(adapter => adapter.CanServe(source))?.Describe(source);

        if (PostSourceAddress.Resolve(source, descriptor) is not { } address)
            return Result<PostSourceHealthModel>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var now = clock.GetUtcNow();
        // The host's row is shared by every source and container on the host; the planner creates it the same way.
        await connection.ExecuteAsync(null,
            """
            INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at) VALUES(@host,@delay,@now,@now)
            ON CONFLICT(host_key) DO UPDATE SET min_delay_ms=EXCLUDED.min_delay_ms,updated_at=EXCLUDED.updated_at
            """, cancellationToken, ("host", address.HostKey), ("delay", minDelayMs), ("now", now));
        var hosts = await PostSourceHealthSql.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await PostSourceHealthSql.ReadRefusalsAsync(connection, [source.Id], cancellationToken);

        return Result<PostSourceHealthModel>.Ok(PostSourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey),
            refusals.GetValueOrDefault(source.Id), now));
    }
}
