using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Handlers;

internal sealed class SourcesRequestHandler(IRegistrationBroker broker, SourceCapabilitiesResolver capabilities)
    : ICommandHandler<UpdateSourceCommand, AppResult<SourceModel>>,
        ICommandHandler<DeclareSourceGroupCommand, AppResult<SourceGroupModel>>,
        IQueryHandler<ListSourceGroupsQuery, AppResult<IReadOnlyList<SourceGroupModel>>>,
        IQueryHandler<GetSourceQuery, AppResult<SourceModel>>,
        IQueryHandler<GetSourceCapabilitiesQuery, AppResult<SourceCapabilitiesModel>>,
        IQueryHandler<ListSourcesQuery, AppResult<IReadOnlyList<SourceModel>>>,
        ICommandHandler<RegisterSourceCommand, AppResult<SourceModel>>
{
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
               && caller.CanRead(container)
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
            || !caller.CanRead(container))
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

        return (await broker.ListSourcesAsync(containerId, ct)).ToAppResult();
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

        return (await broker.RegisterSourceAsync(registration, ct)).ToAppResult();
    }
}
