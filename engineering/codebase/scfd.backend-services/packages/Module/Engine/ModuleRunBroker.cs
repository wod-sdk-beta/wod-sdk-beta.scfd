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

        return await PostgresRunRepository.ReadAsync(connection, runId, cancellationToken) is { } run ? Result<RunModel>.Ok(run)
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

        return Result<IReadOnlyList<RunModel>>.Ok(await PostgresRunRepository.ListAsync(connection, pipelineId, limit, cancellationToken));
    }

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
        var pipelines = await PostgresRunRepository.ReadPostSourceCountsAsync(connection, postSourceId, cancellationToken);
        var runs = await PostgresRunRepository.ReadPostSourcePageAsync(connection, postSourceId, query, ranged, after, size + 1, from, to,
            cancellationToken);
        int? rangedTotal = ranged
            ? await PostgresRunRepository.CountPostSourceRangeAsync(connection, postSourceId, query, from, to, cancellationToken)
            : null;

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
        await PostgresRunRepository.CancelAsync(connection, transaction, runId, clock.GetUtcNow(), cancellationToken);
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
        int changed = await PostgresPipelineRepository.SetPausedAsync(connection, pipelineId, isPaused, clock.GetUtcNow(), cancellationToken);

        if (changed == 0)
            return Result<PipelineModel>.Fail(AppErrorFactory.Conflict("The pipeline cannot change state with its current source permission."));

        return await registry.GetPipelineAsync(pipelineId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);

        return Result<IReadOnlyList<HostHealthModel>>.Ok(await PostgresHostRepository.ReadLanesAsync(connection, cancellationToken));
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
        await PostgresHostRepository.SetMinDelayAsync(connection, address.HostKey, minDelayMs, now, cancellationToken);
        var hosts = await PostgresPostSourceOverviewReadRepository.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await PostgresPostSourceOverviewReadRepository.ReadRefusalsAsync(connection, [source.Id], cancellationToken);

        return Result<PostSourceHealthModel>.Ok(PostSourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey),
            refusals.GetValueOrDefault(source.Id), now));
    }
}
