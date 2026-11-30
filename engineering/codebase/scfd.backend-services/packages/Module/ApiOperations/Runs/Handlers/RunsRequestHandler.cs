using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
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
        ICommandHandler<SetSourceReadingPaceCommand, AppResult<SourceHealthModel>>,
        ICommandHandler<StartPipelineRunCommand, AppResult<RunModel>>,
        IQueryHandler<ListSourceRunsQuery, AppResult<SourceRunPage>>
{
    public async ValueTask<AppResult<IReadOnlyList<RunModel>>> HandleAsync(ListRunsQuery message, CancellationToken ct)
    {
        var (pipelineId, limit, resolvedCaller) = message;

        if (!await AllowedAsync(pipelineId, false, ct, resolvedCaller))
            return AppResult<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.ListAsync(pipelineId, limit, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceRunPage>> HandleAsync(ListSourceRunsQuery message, CancellationToken ct)
    {
        var (sourceId, query, resolvedCaller) = message;

        // A source the caller cannot read answers as missing, so its existence never leaks to another tenant.
        if (resolvedCaller is not { } caller
            || await registry.GetSourceAsync(sourceId, ct) is not Result<SourceModel>.Success { Value: var source }
            || await registry.GetContainerAsync(source.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container, source))
            return AppResult<SourceRunPage>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        return (await runs.ListBySourceAsync(sourceId, query, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<RunModel>> HandleAsync(GetRunQuery message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await AllowedAsync(run.PipelineId, false, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));

        return AppResult<RunModel>.Ok(run);
    }

    public async ValueTask<AppResult<IReadOnlyList<RunAttemptModel>>> HandleAsync(ListRunAttemptsQuery message, CancellationToken ct)
    {
        var (runId, offset, limit, newestFirst, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await AllowedAsync(run.PipelineId, false, ct, resolvedCaller))
            return AppResult<IReadOnlyList<RunAttemptModel>>.Fail(AppErrorFactory.NotFound("The run was not found."));

        if (offset < 0 || limit is < 1 or > 200)
            return AppResult<IReadOnlyList<RunAttemptModel>>.Fail(AppErrorFactory.Validation("Use a page size of 1–200 and a nonnegative offset."));

        return AppResult<IReadOnlyList<RunAttemptModel>>.Ok(await stages.AuditAsync(runId, offset, limit, ct, newestFirst));
    }

    public async ValueTask<AppResult<RunModel>> HandleAsync(CancelRunCommand message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await AllowedAsync(run.PipelineId, true, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));

        return (await runs.CancelAsync(runId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PipelineModel>> HandleAsync(SetPipelinePausedCommand message, CancellationToken ct)
    {
        var (pipelineId, paused, resolvedCaller) = message;

        if (!await AllowedAsync(pipelineId, true, ct, resolvedCaller))
            return AppResult<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.SetPausedAsync(pipelineId, paused, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<HostHealthModel>>> HandleAsync(ListRunHostsQuery message, CancellationToken ct)
    {
        var (containerId, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || await registry.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return AppResult<IReadOnlyList<HostHealthModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        return (await runs.HostsAsync(containerId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceHealthModel>> HandleAsync(SetSourceReadingPaceCommand message, CancellationToken ct)
    {
        return (await runs.SetReadingPaceAsync(message.SourceId, message.MinDelayMs, ct)).ToAppResult();
    }

    private async Task<bool> AllowedAsync(Guid pipelineId, bool write, CancellationToken ct, Caller? resolvedCaller)
    {
        Caller? caller = resolvedCaller;

        if (caller is null || await registry.GetPipelineAsync(pipelineId, ct) is not Result<PipelineModel>.Success { Value: var pipeline }
            || await registry.GetContainerAsync(pipeline.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container })
            return false;

        if (write)
            return caller.CanWrite(container);

        return await registry.GetSourceAsync(pipeline.SourceId, ct) is Result<SourceModel>.Success { Value: var source }
            && caller.CanRead(container, source);
    }

    public async ValueTask<AppResult<RunModel>> HandleAsync(StartPipelineRunCommand message, CancellationToken ct)
    {
        var (pipelineId, kind, resolvedCaller) = message;

        if (!await AllowedAsync(pipelineId, true, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.StartAsync(pipelineId, kind, ct)).ToAppResult();
    }
}
