using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Handlers;

internal sealed class SubscriptionsRequestHandler(IDeliveryBroker delivery, ModuleDeliveryBroker feeds)
    : IQueryHandler<SubscriptionGetAllQuery, AppResult<IReadOnlyList<SubscriptionModel>>>,
        IQueryHandler<GetSubscriptionQuery, AppResult<SubscriptionModel>>,
        IQueryHandler<PullSubscriptionEventsQuery, AppResult<CursorPage<DeliveryEvent>>>,
        ICommandHandler<SetSubscriptionSelectorCommand, AppResult<SelectorUpdateModel>>,
        ICommandHandler<SetSubscriptionStateCommand, AppResult<SubscriptionModel>>,
        ICommandHandler<SubscribeToPostsCommand, AppResult<SubscriptionModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<SubscriptionModel>>> HandleAsync(SubscriptionGetAllQuery message, CancellationToken ct)
    {
        var (tenantId, catalog, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null)
            return AppResult<IReadOnlyList<SubscriptionModel>>.Fail(AppErrorFactory.Unauthorized());
        if (!caller.Scopes.Contains(ScfdScopeConstants.SubscriptionsManage) && !caller.Scopes.Contains(ScfdScopeConstants.EventsRead))
            return AppResult<IReadOnlyList<SubscriptionModel>>.Fail(SubscriptionErrorTexts.ListForbidden.ToError(AppErrorType.Forbidden));
        if (!caller.IsOperator && tenantId is not null && tenantId != caller.TenantId)
            return AppResult<IReadOnlyList<SubscriptionModel>>.Fail(SubscriptionErrors.TenantNotFound());

        var listed = await delivery.GetAllSubscriptionsAsync(caller.IsOperator ? tenantId : caller.TenantId, ct);

        return catalog is null || listed is not Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var held } ? listed.ToAppResult()
            : AppResult<IReadOnlyList<SubscriptionModel>>.Ok([.. held.Where(item => item.Context.GetValueOrDefault("catalog") == catalog)]);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SubscriptionModel>> HandleAsync(GetSubscriptionQuery message, CancellationToken ct)
    {
        var (subscriptionId, resolvedCaller) = message;

        SubscriptionModel? subscription = await OwnedAsync(subscriptionId, ct, resolvedCaller);

        return subscription is null ? AppResult<SubscriptionModel>.Fail(SubscriptionErrors.NotFound())
            : AppResult<SubscriptionModel>.Ok(subscription);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<DeliveryEvent>>> HandleAsync(PullSubscriptionEventsQuery message, CancellationToken ct)
    {
        var (subscriptionId, cursor, limit, resolvedCaller) = message;

        return resolvedCaller is not { } caller ? AppResult<CursorPage<DeliveryEvent>>.Fail(SubscriptionErrors.NotFound())
            : (await feeds.PullAsync(subscriptionId, cursor, limit, caller, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SelectorUpdateModel>> HandleAsync(SetSubscriptionSelectorCommand message, CancellationToken ct)
    {
        var (subscriptionId, change, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || await OwnedAsync(caller, subscriptionId, ct, resolvedCaller) is null)
            return AppResult<SelectorUpdateModel>.Fail(SubscriptionErrors.NotFound());

        var named = change with { UpdatedBy = caller.IsOperator ? "operator" : $"tenant:{caller.TenantId}" };

        return (await delivery.SetSelectorAsync(subscriptionId, named, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SubscriptionModel>> HandleAsync(SetSubscriptionStateCommand message, CancellationToken ct)
    {
        var (subscriptionId, change, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || await OwnedAsync(caller, subscriptionId, ct, resolvedCaller) is null)
            return AppResult<SubscriptionModel>.Fail(SubscriptionErrors.NotFound());

        return (await delivery.SetStateAsync(subscriptionId, change.Status, ct)).ToAppResult();
    }

    private async Task<SubscriptionModel?> OwnedAsync(
        Guid id,
        CancellationToken ct,
        Caller? resolvedCaller)
    {
        return resolvedCaller is { } caller ? await OwnedAsync(caller, id, ct, resolvedCaller) : null;
    }

    private async Task<SubscriptionModel?> OwnedAsync(
        Caller caller,
        Guid id,
        CancellationToken ct,
        Caller? resolvedCaller)
    {
        if (await delivery.GetSubscriptionAsync(id, ct) is not Result<SubscriptionModel>.Success { Value: var subscription })
            return null;

        return caller.IsOperator || subscription.TenantId == caller.TenantId ? subscription : null;
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SubscriptionModel>> HandleAsync(SubscribeToPostsCommand message, CancellationToken ct)
    {
        var (declaration, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || (!caller.IsOperator && caller.TenantId != declaration.TenantId))
            return AppResult<SubscriptionModel>.Fail(SubscriptionErrors.TenantNotFound());

        return (await delivery.SubscribeAsync(declaration, ct)).ToAppResult();
    }
}
