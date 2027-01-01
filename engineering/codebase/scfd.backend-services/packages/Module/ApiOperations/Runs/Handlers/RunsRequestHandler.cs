using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Handlers;

internal sealed class RunsRequestHandler(
    IRunBroker runs,
    IRegistrationBroker registry,
    PipelineStages stages)
    : IQueryHandler<RunGetAllQuery, AppResult<IReadOnlyList<RunModel>>>,
        IQueryHandler<GetRunQuery, AppResult<RunModel>>,
        IQueryHandler<RunAttemptGetAllQuery, AppResult<IReadOnlyList<RunAttemptModel>>>,
        IQueryHandler<RunStepGetAllQuery, AppResult<IReadOnlyList<RunStepModel>>>,
        ICommandHandler<CancelRunCommand, AppResult<RunModel>>,
        ICommandHandler<SetPipelinePausedCommand, AppResult<PipelineModel>>,
        IQueryHandler<RunHostGetAllQuery, AppResult<IReadOnlyList<HostHealthModel>>>,
        ICommandHandler<SetContentSourceReadingPaceCommand, AppResult<ContentSourceHealthModel>>,
        ICommandHandler<StartPipelineRunCommand, AppResult<RunModel>>,
        IQueryHandler<ContentSourceRunGetAllQuery, AppResult<ContentSourceRunPage>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<RunModel>>> HandleAsync(RunGetAllQuery message, CancellationToken ct)
    {
        var (pipelineIds, limit, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<RunModel>>.Fail(pipelineIds.Count > 0
                ? RegistrationErrors.PipelineNotFound(pipelineIds[0])
                : AppErrorFactory.Unauthorized());

        // The broker names an unknown pipeline itself, in the same statement that reads the runs.
        return (await runs.GetAllAsync(pipelineIds, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceRunPage>> HandleAsync(ContentSourceRunGetAllQuery message, CancellationToken ct)
    {
        var (contentSourceId, query, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourceRunPage>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        return (await runs.GetAllByContentSourceAsync(contentSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<RunModel>> HandleAsync(GetRunQuery message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(RunErrors.NotFound());

        return AppResult<RunModel>.Ok(run);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<RunAttemptModel>>> HandleAsync(RunAttemptGetAllQuery message, CancellationToken ct)
    {
        var (runId, offset, limit, isNewestFirst, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<IReadOnlyList<RunAttemptModel>>.Fail(RunErrors.NotFound());

        List<string> broken = [];
        if (offset < 0) broken.Add("Offset");
        if (limit is < 1 or > 200) broken.Add("Limit");
        if (broken.Count > 0)
            return AppResult<IReadOnlyList<RunAttemptModel>>.Fail(RunErrors.AttemptPageInvalid().AtFields([.. broken]));

        return AppResult<IReadOnlyList<RunAttemptModel>>.Ok(await stages.AuditAsync(runId, offset, limit, ct, isNewestFirst));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<RunStepModel>>> HandleAsync(RunStepGetAllQuery message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<IReadOnlyList<RunStepModel>>.Fail(RunErrors.NotFound());

        return (await runs.GetAllStepsAsync(runId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<RunModel>> HandleAsync(CancelRunCommand message, CancellationToken ct)
    {
        var (runId, resolvedCaller) = message;

        if (await runs.GetAsync(runId, ct) is not Result<RunModel>.Success { Value: var run }
            || !await IsAllowedAsync(run.PipelineId, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(RunErrors.NotFound());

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
    public async ValueTask<AppResult<IReadOnlyList<HostHealthModel>>> HandleAsync(RunHostGetAllQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<HostHealthModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await runs.HostsAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceHealthModel>> HandleAsync(SetContentSourceReadingPaceCommand message, CancellationToken ct)
    {
        return (await runs.SetReadingPaceAsync(message.ContentSourceId, message.MinDelayMs, ct)).ToAppResult();
    }

    // Route policies are the only limit; a pipeline the registry does not hold answers as missing.
    private async Task<bool> IsAllowedAsync(
        Guid pipelineId,
        CancellationToken ct,
        Caller? resolvedCaller)
    {
        return resolvedCaller is not null
            && await registry.GetPipelineAsync(pipelineId, ct) is Result<PipelineModel>.Success;
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<RunModel>> HandleAsync(StartPipelineRunCommand message, CancellationToken ct)
    {
        var (pipelineId, kind, resolvedCaller) = message;

        if (!await IsAllowedAsync(pipelineId, ct, resolvedCaller))
            return AppResult<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return (await runs.StartAsync(pipelineId, kind, ct)).ToAppResult();
    }
}
