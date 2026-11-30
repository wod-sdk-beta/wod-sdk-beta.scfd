using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class SourcesRequestHandler(IRegistrationBroker broker, SourceCapabilitiesResolver capabilities)
    : ICommandHandler<UpdateSourceCommand, AppResult<SourceModel>>,
        ICommandHandler<DeclareSourceGroupCommand, AppResult<SourceGroupModel>>,
        IQueryHandler<ListSourceGroupsQuery, AppResult<IReadOnlyList<SourceGroupModel>>>,
        IQueryHandler<GetSourceQuery, AppResult<SourceModel>>,
        IQueryHandler<GetSourceCapabilitiesQuery, AppResult<SourceCapabilitiesModel>>,
        IQueryHandler<ListSourcesQuery, AppResult<IReadOnlyList<SourceModel>>>,
        ICommandHandler<RegisterSourceCommand, AppResult<SourceModel>>
{
    private const string OperatorPosture =
        "Only an operator registers a source that ignores robots.txt or carries a capability policy.";

    public async ValueTask<AppResult<SourceModel>> HandleAsync(UpdateSourceCommand message, CancellationToken ct)
    {
        var (sourceId, update) = message;

        return (await broker.UpdateSourceAsync(sourceId, update, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceGroupModel>> HandleAsync(DeclareSourceGroupCommand message, CancellationToken ct)
    {
        var declaration = message.Declaration;

        return (await broker.DeclareSourceGroupAsync(declaration, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<SourceGroupModel>>> HandleAsync(ListSourceGroupsQuery message, CancellationToken ct)
    {
        var (containerId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<IReadOnlyList<SourceGroupModel>>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return AppResult<IReadOnlyList<SourceGroupModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        return (await broker.ListSourceGroupsAsync(containerId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceModel>> HandleAsync(GetSourceQuery message, CancellationToken ct)
    {
        var (sourceId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<SourceModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetSourceAsync(sourceId, ct) is not Result<SourceModel>.Success { Value: var source })
            return AppResult<SourceModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        return await broker.GetContainerAsync(source.ContainerId, ct) is Result<ContainerModel>.Success { Value: var container }
               && caller.CanRead(container, source)
            ? AppResult<SourceModel>.Ok(source)
            : AppResult<SourceModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));
    }

    public async ValueTask<AppResult<SourceCapabilitiesModel>> HandleAsync(GetSourceCapabilitiesQuery message, CancellationToken ct)
    {
        var (sourceId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<SourceCapabilitiesModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetSourceAsync(sourceId, ct) is not Result<SourceModel>.Success { Value: var source })
            return AppResult<SourceCapabilitiesModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));
        if (await broker.GetContainerAsync(source.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container, source))
            return AppResult<SourceCapabilitiesModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        return AppResult<SourceCapabilitiesModel>.Ok(capabilities.Describe(source));
    }

    public async ValueTask<AppResult<IReadOnlyList<SourceModel>>> HandleAsync(ListSourcesQuery message, CancellationToken ct)
    {
        var (containerId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<IReadOnlyList<SourceModel>>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return AppResult<IReadOnlyList<SourceModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var read = await broker.ListSourcesAsync(containerId, ct);

        return read is Result<IReadOnlyList<SourceModel>>.Success { Value: var sources }
            ? AppResult<IReadOnlyList<SourceModel>>.Ok(sources.Where(source => caller.CanRead(container, source)).ToArray())
            : read.ToAppResult();
    }

    public async ValueTask<AppResult<SourceModel>> HandleAsync(RegisterSourceCommand message, CancellationToken ct)
    {
        var (registration, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<SourceModel>.Fail(AppErrorFactory.Unauthorized());
        if (await broker.GetContainerAsync(registration.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return AppResult<SourceModel>.Fail(RegistrationErrors.ContainerNotFound(registration.ContainerId));
        if (!caller.CanWrite(container))
            return AppResult<SourceModel>.Fail(AppErrorFactory.Forbidden("A tenant registers sources only in its own private containers."));
        if (!caller.IsOperator && (registration.RobotsPolicy != RobotsPolicy.Obey || registration.CapabilityPolicy is not null))
            return AppResult<SourceModel>.Fail(AppErrorFactory.Forbidden(OperatorPosture));

        return (await broker.RegisterSourceAsync(registration, ct)).ToAppResult();
    }
}
