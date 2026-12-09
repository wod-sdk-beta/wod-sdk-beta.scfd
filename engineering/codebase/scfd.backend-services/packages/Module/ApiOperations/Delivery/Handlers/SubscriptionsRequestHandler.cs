using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Handlers;

internal sealed class SubscriptionsRequestHandler(IDeliveryBroker delivery)
    : IQueryHandler<ListSubscriptionsQuery, AppResult<IReadOnlyList<SubscriptionModel>>>,
        IQueryHandler<GetSubscriptionQuery, AppResult<SubscriptionModel>>,
        IQueryHandler<PullSubscriptionEventsQuery, AppResult<CursorPage<DeliveryEvent>>>,
        ICommandHandler<SetSubscriptionSelectorCommand, AppResult<SelectorUpdateModel>>,
        ICommandHandler<SetSubscriptionStateCommand, AppResult<SubscriptionModel>>,
        ICommandHandler<SubscribeToPostsCommand, AppResult<SubscriptionModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<SubscriptionModel>>> HandleAsync(ListSubscriptionsQuery message, CancellationToken ct)
    {
        var (tenantId, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null)
            return AppResult<IReadOnlyList<SubscriptionModel>>.Fail(AppErrorFactory.Unauthorized());
        if (!caller.Scopes.Contains(ScfdScopeConstants.SubscriptionsManage)
            && !(caller.IsIdentitySession && caller.Scopes.Contains(ScfdScopeConstants.EventsRead)))
            return AppResult<IReadOnlyList<SubscriptionModel>>.Fail(AppErrorFactory.Forbidden("The caller cannot list subscriptions."));
        if (!caller.IsOperator && tenantId is not null && tenantId != caller.TenantId)
            return AppResult<IReadOnlyList<SubscriptionModel>>.Fail(AppErrorFactory.NotFound("The tenant was not found."));

        return (await delivery.ListSubscriptionsAsync(caller.IsOperator ? tenantId : caller.TenantId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SubscriptionModel>> HandleAsync(GetSubscriptionQuery message, CancellationToken ct)
    {
        var (subscriptionId, resolvedCaller) = message;

        SubscriptionModel? subscription = await OwnedAsync(subscriptionId, ct, resolvedCaller);

        return subscription is null ? AppResult<SubscriptionModel>.Fail(AppErrorFactory.NotFound("The subscription was not found."))
            : AppResult<SubscriptionModel>.Ok(subscription);
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<DeliveryEvent>>> HandleAsync(PullSubscriptionEventsQuery message, CancellationToken ct)
    {
        var (subscriptionId, cursor, limit, resolvedCaller) = message;

        if (await OwnedAsync(subscriptionId, ct, resolvedCaller) is null)
            return AppResult<CursorPage<DeliveryEvent>>.Fail(AppErrorFactory.NotFound("The subscription was not found."));

        return (await delivery.PullAsync(subscriptionId, cursor, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SelectorUpdateModel>> HandleAsync(SetSubscriptionSelectorCommand message, CancellationToken ct)
    {
        var (subscriptionId, change, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || await OwnedAsync(caller, subscriptionId, ct, resolvedCaller) is null)
            return AppResult<SelectorUpdateModel>.Fail(AppErrorFactory.NotFound("The subscription was not found."));

        var named = change with { UpdatedBy = caller.IsOperator ? "operator" : $"tenant:{caller.TenantId}" };

        return (await delivery.SetSelectorAsync(subscriptionId, named, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SubscriptionModel>> HandleAsync(SetSubscriptionStateCommand message, CancellationToken ct)
    {
        var (subscriptionId, change, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || await OwnedAsync(caller, subscriptionId, ct, resolvedCaller) is null)
            return AppResult<SubscriptionModel>.Fail(AppErrorFactory.NotFound("The subscription was not found."));

        return (await delivery.SetStateAsync(subscriptionId, change.Status, ct)).ToAppResult();
    }

    private async Task<SubscriptionModel?> OwnedAsync(Guid id, CancellationToken ct, Caller? resolvedCaller) =>
        resolvedCaller is { } caller ? await OwnedAsync(caller, id, ct, resolvedCaller) : null;

    private async Task<SubscriptionModel?> OwnedAsync(Caller caller, Guid id, CancellationToken ct, Caller? resolvedCaller)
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
            return AppResult<SubscriptionModel>.Fail(AppErrorFactory.NotFound("The tenant was not found."));

        return (await delivery.SubscribeAsync(declaration, ct)).ToAppResult();
    }
}
