using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class PipelinesRequestHandler(
    IRegistrationBroker broker,
    PipelineStages stages,
    IValidator<PipelineDiscoveryPage> pageValidator)
    : ICommandHandler<UpdatePipelineCommand, AppResult<PipelineModel>>,
        IQueryHandler<GetPipelineQuery, AppResult<PipelineModel>>,
        IQueryHandler<PipelineGetAllQuery, AppResult<IReadOnlyList<PipelineModel>>>,
        IQueryHandler<PipelineStageGetAllQuery, AppResult<IReadOnlyList<PipelineStageModel>>>,
        ICommandHandler<SavePipelineStageCommand, AppResult<bool>>,
        IQueryHandler<PipelineDiscoveryGetAllQuery, AppResult<CursorPage<PipelineDiscoveryModel>>>,
        ICommandHandler<DeclarePipelineCommand, AppResult<PipelineModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PipelineModel>> HandleAsync(UpdatePipelineCommand message, CancellationToken ct)
    {
        var (pipelineId, update, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<PipelineModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetPipelineAsync(pipelineId, ct) is not Result<PipelineModel>.Success { Value: var pipeline })
            return AppResult<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        if (update.Limits is not null && !caller.IsOperator)
            return AppResult<PipelineModel>.Fail(PipelineErrorTexts.LimitsOperatorOnly.ToError(AppErrorType.Forbidden));
        if (!caller.IsOperator && update.Schedules is { } schedules && IsSettingOperatorPacing(schedules, pipeline.Schedules))
            return AppResult<PipelineModel>.Fail(PipelineErrorTexts.PacingOperatorOnly.ToError(AppErrorType.Forbidden));
        if (!caller.IsOperator && IsNamingAnotherPort(update.Scope, pipeline.Scope))
            return AppResult<PipelineModel>.Fail(PipelineErrorTexts.PortOperatorOnly.ToError(AppErrorType.Forbidden));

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
    public async ValueTask<AppResult<IReadOnlyList<PipelineModel>>> HandleAsync(PipelineGetAllQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<PipelineModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await broker.GetAllPipelinesAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PipelineStageModel>>> HandleAsync(PipelineStageGetAllQuery message, CancellationToken ct)
    {
        var (pipelineId, resolvedCaller) = message;

        if (await VisibleAsync(pipelineId, ct, resolvedCaller) is not { } scope)
            return AppResult<IReadOnlyList<PipelineStageModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var values = await stages.GetAllAsync(scope.Pipeline, scope.ContentSource, ct);

        return AppResult<IReadOnlyList<PipelineStageModel>>.Ok(values);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<bool>> HandleAsync(SavePipelineStageCommand message, CancellationToken ct)
    {
        var (pipelineId, schedule, resolvedCaller) = message;

        if (await VisibleAsync(pipelineId, ct, resolvedCaller) is not { } scope)
            return AppResult<bool>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        if (resolvedCaller is not { IsOperator: true } && IsSettingOperatorPacing([schedule], scope.Pipeline.Schedules))
            return AppResult<bool>.Fail(PipelineErrorTexts.PacingOperatorOnly.ToError(AppErrorType.Forbidden));

        return (await stages.SaveAsync(scope.Pipeline, scope.ContentSource, schedule, seedOnly: false, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<PipelineDiscoveryModel>>> HandleAsync(PipelineDiscoveryGetAllQuery message, CancellationToken ct)
    {
        var (pipelineId, page, resolvedCaller) = message;

        if (await VisibleAsync(pipelineId, ct, resolvedCaller) is null)
            return AppResult<CursorPage<PipelineDiscoveryModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (pageValidator.Check(page) is { } invalid)
            return AppResult<CursorPage<PipelineDiscoveryModel>>.Fail(invalid);

        return (await stages.DiscoveriesAsync(pipelineId, page.Status, page.Cursor, page.Limit, ct)).ToAppResult();
    }

    private static bool IsSettingOperatorPacing(IReadOnlyList<ScheduleDeclaration> schedules, IReadOnlyList<ScheduleModel> stored)
    {
        return schedules.Any(schedule =>
        {
            // Access is judged before the rows are validated, so a row may still be null here.
            var current = stored.FirstOrDefault(row => row.Type == schedule?.Type)?.Stage;
            return schedule?.Stage is { } stage && (stage.GapMs != current?.GapMs || stage.Parallel != current?.Parallel);
        });
    }

    /// <summary>Tells whether a scope URL names a non-default port that <paramref name="stored"/> lacks.</summary>
    private static bool IsNamingAnotherPort(PipelineScope? scope, PipelineScope? stored)
    {
        return Uri.TryCreate(scope?.Url?.Trim(), UriKind.Absolute, out var url) && !url.IsDefaultPort
            && !(Uri.TryCreate(stored?.Url?.Trim(), UriKind.Absolute, out var kept) && kept.Scheme == url.Scheme
                 && kept.Port == url.Port
                 && string.Equals(kept.IdnHost, url.IdnHost, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<(PipelineModel Pipeline, ContentSourceModel ContentSource)?> VisibleAsync(
        Guid pipelineId,
        CancellationToken ct,
        Caller? resolvedCaller)
    {
        if (resolvedCaller is null
            || await broker.GetPipelineAsync(pipelineId, ct) is not Result<PipelineModel>.Success { Value: var pipeline }
            || await broker.GetContentSourceAsync(pipeline.ContentSourceId, ct) is not Result<ContentSourceModel>.Success { Value: var source })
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
                return AppResult<PipelineModel>.Fail(PipelineErrorTexts.PacingOperatorOnly.ToError(AppErrorType.Forbidden));
            if (IsNamingAnotherPort(declaration.Scope, null))
                return AppResult<PipelineModel>.Fail(PipelineErrorTexts.PortOperatorOnly.ToError(AppErrorType.Forbidden));
        }

        return (await broker.DeclarePipelineAsync(declaration, ct)).ToAppResult();
    }
}
