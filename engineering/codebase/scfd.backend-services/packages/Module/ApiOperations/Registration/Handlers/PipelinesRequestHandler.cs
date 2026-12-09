using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class PipelinesRequestHandler(IRegistrationBroker broker, PipelineStages stages)
    : ICommandHandler<UpdatePipelineCommand, AppResult<PipelineModel>>,
        IQueryHandler<GetPipelineQuery, AppResult<PipelineModel>>,
        IQueryHandler<ListPipelinesQuery, AppResult<IReadOnlyList<PipelineModel>>>,
        IQueryHandler<ListPipelineStagesQuery, AppResult<IReadOnlyList<PipelineStageModel>>>,
        ICommandHandler<SavePipelineStageCommand, AppResult<bool>>,
        IQueryHandler<ListPipelineDiscoveriesQuery, AppResult<IReadOnlyList<PipelineDiscoveryModel>>>,
        ICommandHandler<DeclarePipelineCommand, AppResult<PipelineModel>>
{
    private const string OperatorPacing =
        "Only an operator sets a stage's request gap and parallel fetches; they pace a host every tenant shares.";

    private const string OperatorPort =
        "Only an operator names a port other than the scheme's default in a pipeline's scope URL.";

    /// <inheritdoc />
    public async ValueTask<AppResult<PipelineModel>> HandleAsync(UpdatePipelineCommand message, CancellationToken ct)
    {
        var (pipelineId, update, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetPipelineAsync(pipelineId, ct) is not Result<PipelineModel>.Success { Value: var pipeline })
            return AppResult<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        if (update.Limits is not null && !caller.IsOperator)
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Forbidden("Only the operator sets a pipeline's limits."));
        if (!caller.IsOperator && update.Schedules is { } schedules && IsSettingOperatorPacing(schedules, pipeline.Schedules))
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Forbidden(OperatorPacing));
        if (!caller.IsOperator && IsNamingAnotherPort(update.Scope, pipeline.Scope))
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Forbidden(OperatorPort));

        return (await broker.UpdatePipelineAsync(pipelineId, update, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PipelineModel>> HandleAsync(GetPipelineQuery message, CancellationToken ct)
    {
        var (pipelineId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetPipelineAsync(pipelineId, ct) is not Result<PipelineModel>.Success { Value: var pipeline })
            return AppResult<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        return AppResult<PipelineModel>.Ok(pipeline);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PipelineModel>>> HandleAsync(ListPipelinesQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<PipelineModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.ListPipelinesAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PipelineStageModel>>> HandleAsync(ListPipelineStagesQuery message, CancellationToken ct)
    {
        var (pipelineId, resolvedCaller) = message;

        if (await VisibleAsync(pipelineId, ct, resolvedCaller) is not { } scope)
            return AppResult<IReadOnlyList<PipelineStageModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var values = await stages.ListAsync(scope.Pipeline, scope.PostSource, ct);

        return AppResult<IReadOnlyList<PipelineStageModel>>.Ok(values);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<bool>> HandleAsync(SavePipelineStageCommand message, CancellationToken ct)
    {
        var (pipelineId, schedule, resolvedCaller) = message;

        if (await VisibleAsync(pipelineId, ct, resolvedCaller) is not { } scope)
            return AppResult<bool>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        if (resolvedCaller is not { IsOperator: true } && IsSettingOperatorPacing([schedule], scope.Pipeline.Schedules))
            return AppResult<bool>.Fail(AppErrorFactory.Forbidden(OperatorPacing));

        return (await stages.SaveAsync(scope.Pipeline, scope.PostSource, schedule, seedOnly: false, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PipelineDiscoveryModel>>> HandleAsync(ListPipelineDiscoveriesQuery message, CancellationToken ct)
    {
        var (pipelineId, status, offset, limit, resolvedCaller) = message;

        if (await VisibleAsync(pipelineId, ct, resolvedCaller) is null)
            return AppResult<IReadOnlyList<PipelineDiscoveryModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (offset < 0 || limit is < 1 or > 200 || status is not (null or "pending" or "captured" or "failed" or "gone"))
            return AppResult<IReadOnlyList<PipelineDiscoveryModel>>.Fail(AppErrorFactory.Validation("Use a known discovery status, a positive page size and a nonnegative offset."));

        return AppResult<IReadOnlyList<PipelineDiscoveryModel>>.Ok(await stages.DiscoveriesAsync(pipelineId, status, offset, limit, ct));
    }

    private static bool IsSettingOperatorPacing(IReadOnlyList<ScheduleDeclaration> schedules, IReadOnlyList<ScheduleModel> stored) =>
        schedules.Any(schedule =>
        {
            var current = stored.FirstOrDefault(row => row.Type == schedule.Type)?.Stage;
            return schedule.Stage is { } stage && (stage.GapMs != current?.GapMs || stage.Parallel != current?.Parallel);
        });

    /// <summary>Tells whether a scope URL names a port other than its scheme's default that <paramref name="stored"/> does
    /// not already name for the same scheme and host.</summary>
    private static bool IsNamingAnotherPort(PipelineScope? scope, PipelineScope? stored) =>
        Uri.TryCreate(scope?.Url?.Trim(), UriKind.Absolute, out var url) && !url.IsDefaultPort
        && !(Uri.TryCreate(stored?.Url?.Trim(), UriKind.Absolute, out var kept) && kept.Scheme == url.Scheme
             && kept.Port == url.Port && string.Equals(kept.IdnHost, url.IdnHost, StringComparison.OrdinalIgnoreCase));

    private async Task<(PipelineModel Pipeline, PostSourceModel PostSource)?> VisibleAsync(Guid pipelineId, CancellationToken ct, Caller? resolvedCaller)
    {
        if (resolvedCaller is null
            || await broker.GetPipelineAsync(pipelineId, ct) is not Result<PipelineModel>.Success { Value: var pipeline }
            || await broker.GetPostSourceAsync(pipeline.PostSourceId, ct) is not Result<PostSourceModel>.Success { Value: var source })
            return null;

        return (pipeline, source);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PipelineModel>> HandleAsync(DeclarePipelineCommand message, CancellationToken ct)
    {
        var (declaration, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Unauthorized());

        if (!caller.IsOperator)
        {
            if (IsSettingOperatorPacing(declaration.Schedules, []))
                return AppResult<PipelineModel>.Fail(AppErrorFactory.Forbidden(OperatorPacing));
            if (IsNamingAnotherPort(declaration.Scope, null))
                return AppResult<PipelineModel>.Fail(AppErrorFactory.Forbidden(OperatorPort));
        }

        return (await broker.DeclarePipelineAsync(declaration, ct)).ToAppResult();
    }
}
