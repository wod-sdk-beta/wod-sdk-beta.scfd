using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;
using WoW.Two.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Engine;

/// <summary>Implements execution control over the durable engine tables.</summary>
internal sealed class ModuleRunBroker(
    [FromKeyedServices(HarvestModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IRegistrationBroker registry,
    IEnumerable<ISourceAdapter> adapters,
    TimeProvider clock, IServiceProvider services) : IRunBroker
{
    public async Task<Result<RunModel>> StartAsync(Guid pipelineId, WorkKind kind = WorkKind.Capture, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(kind))
            return Result<RunModel>.Fail(AppErrorFactory.Validation("Unknown work kind."));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        await EngineSql.ExecuteAsync(connection, transaction,
            "SELECT pg_advisory_xact_lock(hashtextextended('harvest:scheduler',0))", cancellationToken);

        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (await registry.GetSourceAsync(pipeline.SourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source })
            return Result<RunModel>.Fail(RegistrationErrors.SourceNotFound(pipeline.SourceId));

        Result<Guid> queued = await RunPlanner.QueueAsync(connection, transaction, pipeline, source, [.. adapters], services, kind,
            clock.GetUtcNow(), null, null, cancellationToken);

        if (queued is Result<Guid>.Failure failure)
            return Result<RunModel>.Fail(failure.Error);

        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(((Result<Guid>.Success)queued).Value, cancellationToken);
    }

    public async Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = EngineSql.Command(connection, null,
            $"SELECT {EngineSql.RunColumns} FROM scfd.runs WHERE id=@id", ("id", runId));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken) ? Result<RunModel>.Ok(EngineSql.Run(reader))
            : Result<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));
    }

    public async Task<Result<IReadOnlyList<RunModel>>> ListAsync(Guid pipelineId, int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200)
            return Result<IReadOnlyList<RunModel>>.Fail(AppErrorFactory.Validation("Limit must be between 1 and 200."));
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success)
            return Result<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = EngineSql.Command(connection, null,
            $"""
            SELECT {EngineSql.RunColumns}
            FROM scfd.runs
            WHERE pipeline_id=@id
            ORDER BY queued_at DESC,id DESC
            LIMIT @limit
            """,
            ("id", pipelineId), ("limit", limit));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        var runs = new List<RunModel>();
        while (await reader.ReadAsync(cancellationToken))
            runs.Add(EngineSql.Run(reader));

        return Result<IReadOnlyList<RunModel>>.Ok(runs);
    }

    /// <summary>Holds one keyset page of a source's runs, one more than <c>@take</c> asked for so the extra row tells a next
    /// page exists. Each pipeline reads its own newest runs through <c>ix_harvest_runs_pipeline_keyset</c>, so a page costs
    /// at most <c>@take</c> rows per pipeline whatever the history's length.</summary>
    internal static readonly string SourceRunPageSql = SourceRunPage(ranged: false);

    /// <summary>Holds the same page of the runs that finished in <c>[@from, @to)</c>; either end may be null.
    /// <c>ix_harvest_runs_pipeline_finished</c> serves the range per pipeline.</summary>
    internal static readonly string SourceRunRangePageSql = SourceRunPage(ranged: true);

    /// <summary>Holds the range predicate of <see cref="SourceRunQuery.From"/> and <see cref="SourceRunQuery.To"/> on
    /// <c>finished_at</c>, the column the summary's activity grid buckets its days by; an active run has none and drops out.</summary>
    private const string RunRangeSql =
        "finished_at >= coalesce(@from::timestamptz, '-infinity'::timestamptz) AND finished_at < coalesce(@to::timestamptz, 'infinity'::timestamptz)";

    /// <summary>Counts a source's runs that finished in <c>[@from, @to)</c> under the page's pipeline and attention filters:
    /// a ranged page's total. <c>ix_harvest_runs_pipeline_finished</c> answers it, its included status and reason deciding
    /// attention.</summary>
    internal const string SourceRunRangeCountSql = $"""
        SELECT coalesce(sum(c.n), 0)::int
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*) AS n
            FROM scfd.runs
            WHERE pipeline_id = p.id AND {RunRangeSql}
              AND (@attention::boolean IS NULL OR {EngineSql.RunNeedsAttention} = @attention::boolean)) c
        WHERE p.source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        """;

    private static string SourceRunPage(bool ranged) => $"""
        SELECT r.*
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT {EngineSql.RunColumns}
            FROM scfd.runs
            WHERE pipeline_id = p.id{(ranged ? " AND " + RunRangeSql : "")}
              AND (@attention::boolean IS NULL OR {EngineSql.RunNeedsAttention} = @attention::boolean)
              AND (@queued::timestamptz IS NULL OR (queued_at, id) < (@queued::timestamptz, @after::uuid))
            ORDER BY queued_at DESC, id DESC
            LIMIT @take) r
        WHERE p.source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        ORDER BY r.queued_at DESC, r.id DESC
        LIMIT @take
        """;

    /// <summary>Holds the source's runs counted per pipeline over the whole history; a pipeline without runs counts zero.</summary>
    internal const string SourceRunCountsSql = $"""
        SELECT p.id, c.total, c.attention
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*)::int AS total, (count(*) FILTER (WHERE {EngineSql.RunNeedsAttention}))::int AS attention
            FROM scfd.runs WHERE pipeline_id = p.id) c
        WHERE p.source_id = @source
        ORDER BY p.id
        """;

    public async Task<Result<SourceRunPage>> ListBySourceAsync(Guid sourceId, SourceRunQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success)
            return Result<SourceRunPage>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        (DateTimeOffset QueuedAt, Guid Id)? after = null;
        if (!string.IsNullOrWhiteSpace(query.PageToken))
        {
            if (!PageTokenMapper.TryDecode(query.PageToken, [typeof(DateTimeOffset), typeof(Guid)], out var keys)
                || keys[0] is not DateTimeOffset queuedAt || keys[1] is not Guid runId)
                return Result<SourceRunPage>.Fail(RunErrors.PageTokenInvalid());

            after = (queuedAt.ToUniversalTime(), runId);
        }

        if (RunErrors.IsRangeInvalid(query))
            return Result<SourceRunPage>.Fail(RunErrors.RangeInvalid());

        bool ranged = query.From is not null || query.To is not null;
        // The store takes timestamptz parameters in UTC only.
        DateTimeOffset? from = query.From?.ToUniversalTime(), to = query.To?.ToUniversalTime();
        int size = PageSizeMapper.Clamp(query.PageSize ?? SourceRunQuery.DefaultPageSize, SourceRunQuery.MaxPageSize);
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var pipelines = new List<SourceRunPipelineCount>();
        await using (NpgsqlCommand command = EngineSql.Command(connection, null, SourceRunCountsSql, ("source", sourceId)))
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                pipelines.Add(new SourceRunPipelineCount(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt32(2)));
        }

        var runs = new List<RunModel>(size + 1);
        await using (NpgsqlCommand command = EngineSql.Command(connection, null, ranged ? SourceRunRangePageSql : SourceRunPageSql,
            ("source", sourceId), ("pipeline", query.PipelineId), ("attention", query.NeedsAttention),
            ("queued", after?.QueuedAt), ("after", after?.Id), ("take", size + 1), ("from", from), ("to", to)))
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                runs.Add(EngineSql.Run(reader));
        }

        int? rangedTotal = null;
        if (ranged)
        {
            await using NpgsqlCommand command = EngineSql.Command(connection, null, SourceRunRangeCountSql, ("source", sourceId),
                ("pipeline", query.PipelineId), ("attention", query.NeedsAttention), ("from", from), ("to", to));
            rangedTotal = (int)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        string? next = null;
        if (runs.Count > size)
        {
            runs.RemoveAt(size);
            next = PageTokenMapper.Encode([runs[^1].QueuedAtUtc, runs[^1].Id]);
        }

        var counts = SourceRunCounts.Of(pipelines);

        return Result<SourceRunPage>.Ok(new SourceRunPage(runs, size, next,
            rangedTotal ?? counts.Matching(query.PipelineId, query.NeedsAttention), counts));
    }

    public async Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        await EngineSql.ExecuteAsync(connection, transaction,
            """
            UPDATE scfd.runs SET status='cancelled',cancellation_requested=true,finished_at=@now,completion_reason='cancelled'
            WHERE id=@id AND status IN ('queued','running','paused');
            UPDATE scfd.work_item SET state='blocked',lease_owner=NULL,lease_until=NULL,finished_at=@now,last_error='Run cancelled'
            WHERE run_id=@id AND state IN ('queued','running');
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='cancelled',message='Run cancelled'
            WHERE run_id=@id AND finished_at IS NULL
            """, cancellationToken, ("id", runId), ("now", clock.GetUtcNow()));
        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(runId, cancellationToken);
    }

    public async Task<Result<PipelineModel>> SetPausedAsync(Guid pipelineId, bool paused, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        // A resume of a section whose source the instance turned off is refused, as a manual run is.
        if (!paused && await registry.GetSourceAsync(pipeline.SourceId, cancellationToken) is Result<SourceModel>.Success { Value.TurnedOn: false })
            return Result<PipelineModel>.Fail(SourceCatalogConstants.TurnedOff());

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        int changed = await EngineSql.ExecuteAsync(connection, null,
            $"""
            UPDATE scfd.pipelines p SET state=@state,pause_reason=@reason,state_since=@now
            FROM scfd.sources s WHERE p.id=@id AND s.id=p.source_id
              AND (p.state='active' OR (p.state='paused' AND p.pause_reason='operator'))
              AND (@paused OR (s.permission IN ('open','granted') AND s.state='active' AND NOT {CatalogGate.SourceOff}))
            """, cancellationToken, ("id", pipelineId), ("paused", paused), ("state", paused ? "paused" : "active"),
            ("reason", paused ? "operator" : null), ("now", clock.GetUtcNow()));

        if (changed == 0)
            return Result<PipelineModel>.Fail(AppErrorFactory.Conflict("The pipeline cannot change state with its current source permission."));

        return await registry.GetPipelineAsync(pipelineId, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(Guid containerId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetContainerAsync(containerId, cancellationToken) is not Result<WoW.Two.Sdk.Beta.Be.Harvest.Containers.ContainerModel>.Success)
            return Result<IReadOnlyList<HostHealthModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = EngineSql.Command(connection, null,
            """
            SELECT l.host_key,l.lane,l.paused_until,l.consecutive_failures,l.last_challenge_kind,
              count(*) FILTER(WHERE w.state='queued')::int,count(*) FILTER(WHERE w.state='running')::int
            FROM scfd.host_lane l JOIN scfd.work_item w ON w.host_key=l.host_key AND w.lane=l.lane
            WHERE w.container_id=@container GROUP BY l.host_key,l.lane ORDER BY l.host_key,l.lane
            """, ("container", containerId));
        var hosts = new List<HostHealthModel>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            hosts.Add(new HostHealthModel
            {
                HostKey = reader.GetString(0), Lane = reader.GetString(1),
                PausedUntilUtc = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                ConsecutiveFailures = reader.GetInt32(3), LastChallengeKind = reader.IsDBNull(4) ? null : reader.GetString(4),
                Queued = reader.GetInt32(5), Running = reader.GetInt32(6),
            });

        return Result<IReadOnlyList<HostHealthModel>>.Ok(hosts);
    }

    public async Task<Result<SourceHealthModel>> SetReadingPaceAsync(Guid sourceId, int minDelayMs, CancellationToken cancellationToken = default)
    {
        if (minDelayMs is < SourceConstants.MinReadingDelayMs or > SourceConstants.MaxReadingDelayMs)
            return Result<SourceHealthModel>.Fail(AppErrorFactory.Validation(
                $"The reading pace must be {SourceConstants.MinReadingDelayMs}–{SourceConstants.MaxReadingDelayMs} ms."));
        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source })
            return Result<SourceHealthModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        var descriptor = adapters.LastOrDefault(adapter => adapter.Serves(source))?.Describe(source);

        if (SourceAddress.Resolve(source, descriptor) is not { } address)
            return Result<SourceHealthModel>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var now = clock.GetUtcNow();
        // The host's row is shared by every source and container on the host; the planner creates it the same way.
        await EngineSql.ExecuteAsync(connection, null,
            """
            INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at) VALUES(@host,@delay,@now,@now)
            ON CONFLICT(host_key) DO UPDATE SET min_delay_ms=EXCLUDED.min_delay_ms,updated_at=EXCLUDED.updated_at
            """, cancellationToken, ("host", address.HostKey), ("delay", minDelayMs), ("now", now));
        var hosts = await SourceHealthSql.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await SourceHealthSql.ReadRefusalsAsync(connection, [source.Id], cancellationToken);

        return Result<SourceHealthModel>.Ok(SourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey),
            refusals.GetValueOrDefault(source.Id), now));
    }
}
