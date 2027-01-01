using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Delivery;

/// <summary>Integrates pull subscriptions over the SCFD service.</summary>
internal sealed class ApiDeliveryBroker(HttpClient http) : IDeliveryBroker
{
    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<SubscriptionModel>(http, HttpMethod.Post, DeliveryRouteConstants.Subscriptions, declaration, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<SubscriptionModel>(http, HttpMethod.Get, $"{DeliveryRouteConstants.Subscriptions}/{subscriptionId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SubscriptionModel>>> GetAllSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<SubscriptionModel>>(http, HttpMethod.Get,
            DeliveryRouteConstants.Subscriptions + (tenantId is { } id ? $"?{DeliveryRouteConstants.TenantIdParameter}={id}" : string.Empty), null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<CursorPage<DeliveryEvent>>> PullAsync(
        Guid subscriptionId,
        string? cursor = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<CursorPage<DeliveryEvent>>(http, HttpMethod.Get,
            $"{DeliveryRouteConstants.Subscriptions}/{subscriptionId}/{DeliveryRouteConstants.Events}?{DeliveryRouteConstants.LimitParameter}={limit}"
            + (cursor is null ? string.Empty : $"&{DeliveryRouteConstants.CursorParameter}={Uri.EscapeDataString(cursor)}"), null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<SelectorUpdateModel>> SetSelectorAsync(
        Guid subscriptionId,
        SelectorUpdate update,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<SelectorUpdateModel>(http, HttpMethod.Put, $"{DeliveryRouteConstants.Subscriptions}/{subscriptionId}/{DeliveryRouteConstants.Selector}", update, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> SetStateAsync(
        Guid subscriptionId,
        SubscriptionStatus state,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<SubscriptionModel>(http, HttpMethod.Put, $"{DeliveryRouteConstants.Subscriptions}/{subscriptionId}/{DeliveryRouteConstants.State}",
            new SubscriptionStateUpdate { Status = state }, cancellationToken);
    }
}
