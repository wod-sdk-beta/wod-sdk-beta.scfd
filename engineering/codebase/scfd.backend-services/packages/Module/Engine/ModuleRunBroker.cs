using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Implements execution control over the durable engine tables.</summary>
internal sealed class ModuleRunBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    ScfdDbContext db,
    IRegistrationBroker registry,
    SourceReaders readers,
    EligibleContentSources eligible,
    IValidator<StartRunRequest> startValidator,
    IValidator<SetReadingPaceRequest> paceValidator,
    IUtcClock clock,
    IServiceProvider services) : IRunBroker
{
    /// <inheritdoc />
    public async Task<Result<RunModel>> StartAsync(
        Guid pipelineId,
        WorkType kind = WorkType.Capture,
        CancellationToken cancellationToken = default)
    {
        if (startValidator.Check(new StartRunRequest { PipelineId = pipelineId, Type = kind }) is { } invalid)
            return Result<RunModel>.Fail(invalid);

        // The context owns the transaction, so what the registry reads under the lock uses the lock's connection.
        await using IDbContextTransaction owned = await db.Database.BeginTransactionAsync(cancellationToken);
        var transaction = (NpgsqlTransaction)owned.GetDbTransaction();
        NpgsqlConnection connection = transaction.Connection!;
        await PostgresRunRepository.LockSchedulerAsync(connection, transaction, cancellationToken);

        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (await registry.GetContentSourceAsync(pipeline.ContentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<RunModel>.Fail(RegistrationErrors.ContentSourceNotFound(pipeline.ContentSourceId));

        Result<Guid> queued = await RunPlanner.QueueAsync(connection, transaction, pipeline, source, readers, services, kind,
            clock.UtcNow, null, null, eligible.Ids, cancellationToken);

        if (queued is Result<Guid>.Failure failure)
            return Result<RunModel>.Fail(failure.Error);

        await owned.CommitAsync(cancellationToken);

        return await GetAsync(((Result<Guid>.Success)queued).Value, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);

        if (await PostgresRunRepository.ReadAsync(connection, runId, cancellationToken) is not { } run)
            return Result<RunModel>.Fail(RunErrors.NotFound());

        return Result<RunModel>.Ok(run with { Sections = await PostgresRunRepository.ReadSectionsAsync(connection, runId, cancellationToken) });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RunModel>>> GetAllAsync(
        IReadOnlyCollection<Guid> pipelineIds,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pipelineIds);

        Guid[] named = [.. pipelineIds.Distinct()];

        if (RunErrors.ListInvalid(named.Length, limit) is { } invalid)
            return Result<IReadOnlyList<RunModel>>.Fail(
                invalid.AtFields(invalid.MessageKey() == RunErrorTexts.TooManyPipelines.Key ? "PipelineId" : "Limit"));

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var (runs, read) = await PostgresRunRepository.GetAllAsync(connection, named, limit, cancellationToken);

        foreach (var pipelineId in named)
            if (!read.Contains(pipelineId))
                return Result<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return Result<IReadOnlyList<RunModel>>.Ok(runs);
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceRunPage>> GetAllByContentSourceAsync(
        Guid contentSourceId,
        ContentSourceRunQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success)
            return Result<ContentSourceRunPage>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        (DateTimeOffset QueuedAt, Guid Id)? after = null;
        if (!string.IsNullOrWhiteSpace(query.PageToken))
        {
            if (!PageTokenMapper.TryDecode(query.PageToken, [typeof(DateTimeOffset), typeof(Guid)], out var keys)
                || keys[0] is not DateTimeOffset queuedAt || keys[1] is not Guid runId)
                return Result<ContentSourceRunPage>.Fail(RunErrors.PageTokenInvalid().AtFields(nameof(ContentSourceRunQuery.PageToken)));

            after = (queuedAt.ToUniversalTime(), runId);
        }

        if (RunErrors.IsRangeInvalid(query))
            return Result<ContentSourceRunPage>.Fail(RunErrors.RangeInvalid().AtFields(nameof(ContentSourceRunQuery.From)));

        bool ranged = query.From is not null || query.To is not null;
        // The store takes timestamptz parameters in UTC only.
        DateTimeOffset? from = query.From?.ToUniversalTime(), to = query.To?.ToUniversalTime();
        int size = PageSizeMapper.Clamp(query.PageSize ?? ContentSourceRunQuery.DefaultPageSize, ContentSourceRunQuery.MaxPageSize);
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var pipelines = await PostgresRunRepository.ReadContentSourceCountsAsync(connection, contentSourceId, cancellationToken);
        var runs = await PostgresRunRepository.ReadContentSourcePageAsync(connection, contentSourceId, query, ranged, after, size + 1, from, to,
            cancellationToken);
        int? rangedTotal = ranged
            ? await PostgresRunRepository.CountContentSourceRangeAsync(connection, contentSourceId, query, from, to, cancellationToken)
            : null;

        string? next = null;
        if (runs.Count > size)
        {
            runs.RemoveAt(size);
            next = PageTokenMapper.Encode([runs[^1].QueuedAtUtc, runs[^1].Id]);
        }

        var counts = ContentSourceRunCounts.Of(pipelines);

        return Result<ContentSourceRunPage>.Ok(new ContentSourceRunPage(runs, size, next,
            rangedTotal ?? counts.Matching(query.PipelineId, query.IsAttentionNeeded), counts));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RunStepModel>>> GetAllStepsAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var steps = await PostgresWorkItemRepository.ReadStepsAsync(connection, runId, cancellationToken);

        // Only an empty answer needs the second read that tells it from an unknown run.
        if (steps.Count == 0 && await PostgresRunRepository.ReadAsync(connection, runId, cancellationToken) is null)
            return Result<IReadOnlyList<RunStepModel>>.Fail(RunErrors.NotFound());

        return Result<IReadOnlyList<RunStepModel>>.Ok(steps);
    }

    /// <inheritdoc />
    public async Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        // Given back before the read, which opens a connection of its own.
        await using (NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken))
        await using (NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            await PostgresRunRepository.CancelAsync(connection, transaction, runId, clock.UtcNow, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await GetAsync(runId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> SetPausedAsync(
        Guid pipelineId,
        bool isPaused,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        // A resume of a section whose source the instance turned off is refused, as a manual run is.
        if (!isPaused && await registry.GetContentSourceAsync(pipeline.ContentSourceId, cancellationToken) is Result<ContentSourceModel>.Success { Value.IsTurnedOn: false })
            return Result<PipelineModel>.Fail(ContentSourceCatalogConstants.TurnedOff());

        // Given back before the read, which opens a connection of its own.
        int changed;
        await using (NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken))
            changed = await PostgresPipelineRepository.SetPausedAsync(connection, pipelineId, isPaused, clock.UtcNow, cancellationToken);

        if (changed == 0)
            return Result<PipelineModel>.Fail(RunErrors.PipelineStateLocked());

        return await registry.GetPipelineAsync(pipelineId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);

        return Result<IReadOnlyList<HostHealthModel>>.Ok(await PostgresHostRepository.ReadLanesAsync(connection, clock.UtcNow, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceHealthModel>> SetReadingPaceAsync(
        Guid contentSourceId,
        int minDelayMs,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<ContentSourceHealthModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));
        if (paceValidator.Check(new SetReadingPaceRequest { MinDelayMs = minDelayMs }) is { } invalid)
            return Result<ContentSourceHealthModel>.Fail(invalid);

        var descriptor = readers.Of(source)?.Describe(source);

        if (ContentSourceAddress.Resolve(source, descriptor) is not { } address)
            return Result<ContentSourceHealthModel>.Fail(RunErrors.SourceAddressInvalid());

        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        var now = clock.UtcNow;
        await PostgresHostRepository.SetMinDelayAsync(connection, address.HostKey, minDelayMs, now, cancellationToken);
        var hosts = await PostgresContentSourceOverviewReadRepository.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await PostgresContentSourceOverviewReadRepository.ReadRefusalsAsync(connection, [source.Id], cancellationToken);

        return Result<ContentSourceHealthModel>.Ok(ContentSourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey),
            refusals.GetValueOrDefault(source.Id), now));
    }
}
