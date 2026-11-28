using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Handlers;

internal sealed class ContainersRequestHandler(IRegistrationBroker broker)
    : IQueryHandler<GetContainerQuery, AppResult<ContainerModel>>,
        IQueryHandler<ListContainersQuery, AppResult<IReadOnlyList<ContainerModel>>>,
        ICommandHandler<RegisterContainerCommand, AppResult<ContainerModel>>
{
    public async ValueTask<AppResult<ContainerModel>> HandleAsync(GetContainerQuery message, CancellationToken ct)
    {
        var (containerId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<ContainerModel>.Fail(AppErrorFactory.Unauthorized());

        return await broker.GetContainerAsync(containerId, ct) switch
        {
            Result<ContainerModel>.Success { Value: var container } when caller.CanRead(container) =>
                AppResult<ContainerModel>.Ok(container),
            Result<ContainerModel>.Failure { Error: var error } => AppResult<ContainerModel>.Fail(error),
            _ => AppResult<ContainerModel>.Fail(RegistrationErrors.ContainerNotFound(containerId)),
        };
    }

    public async ValueTask<AppResult<IReadOnlyList<ContainerModel>>> HandleAsync(ListContainersQuery message, CancellationToken ct)
    {
        var (tenantId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<IReadOnlyList<ContainerModel>>.Fail(AppErrorFactory.Unauthorized());

        var listed = await broker.ListContainersAsync(caller.IsOperator ? tenantId : null, ct);

        return listed.Match<AppResult<IReadOnlyList<ContainerModel>>>(
            containers => AppResult<IReadOnlyList<ContainerModel>>.Ok([.. containers.Where(container => caller.IsOperator || (caller.CanRead(container) && (tenantId is null || container.TenantId == tenantId)))]),
            appFailure => AppResult<IReadOnlyList<ContainerModel>>.Fail(appFailure));
    }

    public async ValueTask<AppResult<ContainerModel>> HandleAsync(RegisterContainerCommand message, CancellationToken ct)
    {
        var (registration, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<ContainerModel>.Fail(AppErrorFactory.Unauthorized());
        if (!caller.IsOperator && (registration.Kind != ContainerKind.Private || registration.TenantId != caller.TenantId))
            return AppResult<ContainerModel>.Fail(AppErrorFactory.Forbidden("A tenant registers only its own private containers."));

        return (await broker.RegisterContainerAsync(registration, ct)).ToAppResult();
    }
}
