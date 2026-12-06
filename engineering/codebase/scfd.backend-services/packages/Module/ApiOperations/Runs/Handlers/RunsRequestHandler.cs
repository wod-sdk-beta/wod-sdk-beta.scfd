using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Handlers;

internal sealed class RunsRequestHandler(IRunBroker runs, IRegistrationBroker registry, PipelineStages stages)
    : IQueryHandler<ListRunsQuery, AppResult<IReadOnlyList<RunModel>>>,
        IQueryHandler<GetRunQuery, AppResult<RunModel>>,
        IQueryHandler<ListRunAttemptsQuery, AppResult<IReadOnlyList<RunAttemptModel>>>,
        ICommandHandler<CancelRunCommand, AppResult<RunModel>>,
        ICommandHandler<SetPipelinePausedCommand, AppResult<PipelineModel>>,
        IQueryHandler<ListRunHostsQuery, AppResult<IReadOnlyList<HostHealthModel>>>,
        ICommandHandler<SetPostSourceReadingPaceCommand, AppResult<PostSourceHealthModel>>,
        ICommandHandler<StartPipelineRunCommand, AppResult<RunModel>>,
        IQueryHandler<ListPostSourceRunsQuery, AppResult<PostSourceRunPage>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<RunModel>>> HandleAsync(ListRunsQuery message, CancellationToken ct)
    {
        var (pipelineId, limit, resolvedCaller) = message;

        if (!await IsAllowedAsync(pipelineId, ct, resolvedCaller))
            return AppResult<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.ListAsync(pipelineId, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceRunPage>> HandleAsync(ListPostSourceRunsQuery message, CancellationToken ct)
    {
        var (postSourceId, query, resolvedCaller) = message;

        if (resolvedCaller is null
            || await registry.GetPostSourceAsync(postSourceId, ct) is not Result<PostSourceModel>)
            return AppResult<PostSourceRunPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        return (await runs.ListByPostSourceAsync(postSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<RunModel>> HandleAsync(GetRunQuery message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));

        return AppResult<RunModel>.Ok(run);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<RunAttemptModel>>> HandleAsync(ListRunAttemptsQuery message, CancellationToken ct)
    {
        var (runId, offset, limit, isNewestFirst, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<IReadOnlyList<RunAttemptModel>>.Fail(AppErrorFactory.NotFound("The run was not found."));

        if (offset < 0 || limit is < 1 or > 200)
            return AppResult<IReadOnlyList<RunAttemptModel>>.Fail(AppErrorFactory.Validation("Use a page size of 1–200 and a nonnegative offset."));

        return AppResult<IReadOnlyList<RunAttemptModel>>.Ok(await stages.AuditAsync(runId, offset, limit, ct, isNewestFirst));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<RunModel>> HandleAsync(CancelRunCommand message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));

        return (await runs.CancelAsync(runId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PipelineModel>> HandleAsync(SetPipelinePausedCommand message, CancellationToken ct)
    {
        var (pipelineId, isPaused, resolvedCaller) = message;

        if (!await IsAllowedAsync(pipelineId, ct, resolvedCaller))
            return AppResult<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.SetPausedAsync(pipelineId, isPaused, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<HostHealthModel>>> HandleAsync(ListRunHostsQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<HostHealthModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await runs.HostsAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceHealthModel>> HandleAsync(SetPostSourceReadingPaceCommand message, CancellationToken ct)
    {
        return (await runs.SetReadingPaceAsync(message.PostSourceId, message.MinDelayMs, ct)).ToAppResult();
    }

    // Route scopes are the only limit; a pipeline the registry does not hold answers as missing.
    private async Task<bool> IsAllowedAsync(Guid pipelineId, CancellationToken ct, Caller? resolvedCaller) =>
        resolvedCaller is not null && await registry.GetPipelineAsync(pipelineId, ct) is Result<PipelineModel>.Success;

    /// <inheritdoc />
    public async ValueTask<AppResult<RunModel>> HandleAsync(StartPipelineRunCommand message, CancellationToken ct)
    {
        var (pipelineId, kind, resolvedCaller) = message;

        if (!await IsAllowedAsync(pipelineId, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.StartAsync(pipelineId, kind, ct)).ToAppResult();
    }
}
