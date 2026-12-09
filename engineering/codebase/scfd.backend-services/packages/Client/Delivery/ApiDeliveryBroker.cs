using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;

/// <summary>Integrates pull subscriptions over the SCFD service.</summary>
internal sealed class ApiDeliveryBroker(HttpClient http) : IDeliveryBroker
{
    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SubscriptionModel>(http, HttpMethod.Post, DeliveryRouteConstants.Subscriptions, declaration, cancellationToken);
    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SubscriptionModel>(http, HttpMethod.Get, $"{DeliveryRouteConstants.Subscriptions}/{subscriptionId}", null, cancellationToken);
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SubscriptionModel>>> ListSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<SubscriptionModel>>(http, HttpMethod.Get,
            DeliveryRouteConstants.Subscriptions + (tenantId is { } id ? $"?tenantId={id}" : string.Empty), null, cancellationToken);
    /// <inheritdoc />
    public Task<Result<CursorPage<DeliveryEvent>>> PullAsync(Guid subscriptionId, string? cursor = null, int limit = 100, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<CursorPage<DeliveryEvent>>(http, HttpMethod.Get,
            $"{DeliveryRouteConstants.Subscriptions}/{subscriptionId}/events?limit={limit}" + (cursor is null ? string.Empty : $"&cursor={Uri.EscapeDataString(cursor)}"), null, cancellationToken);
    /// <inheritdoc />
    public Task<Result<SelectorUpdateModel>> SetSelectorAsync(Guid subscriptionId, SelectorUpdate update, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SelectorUpdateModel>(http, HttpMethod.Put, DeliveryRouteConstants.Selector(subscriptionId), update, cancellationToken);
    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> SetStateAsync(Guid subscriptionId, SubscriptionStatus state, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SubscriptionModel>(http, HttpMethod.Put, DeliveryRouteConstants.State(subscriptionId), new SubscriptionStateUpdate { Status = state }, cancellationToken);
}
