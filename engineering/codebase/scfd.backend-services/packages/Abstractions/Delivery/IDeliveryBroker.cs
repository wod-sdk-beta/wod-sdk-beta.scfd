using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Registers pull subscriptions and reads their durable, resumable event logs.</summary>
public interface IDeliveryBroker
{
    /// <summary>Subscribes a tenant to a pipeline, or with a selector to Layer 1 tags and sources.</summary>
    /// <remarks>Supply a pipeline for a channel, or a selector and name; <c>Since</c> backfill needs a start.</remarks>
    /// <returns>The subscription; <c>Conflict</c> when the tenant already has it and has not archived it.</returns>
    Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default);
    /// <summary>Reads a subscription and how far behind its reader is.</summary>
    Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
    /// <summary>Gets all subscriptions, or only a specified tenant's, and how far behind each reader is.</summary>
    Task<Result<IReadOnlyList<SubscriptionModel>>> GetAllSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default);
    /// <summary>Reads committed events below the snapshot horizon; an old cursor replays the same events.</summary>
    /// <remarks>Marks the page as read by the subscriber; an operator's pull over HTTP marks nothing.</remarks>
    Task<Result<CursorPage<DeliveryEvent>>> PullAsync(
        Guid subscriptionId,
        string? cursor = null,
        int limit = 100,
        CancellationToken cancellationToken = default);
    /// <summary>Replaces a selector subscription's selector and re-judges its window on the same cursor.</summary>
    Task<Result<SelectorUpdateModel>> SetSelectorAsync(
        Guid subscriptionId,
        SelectorUpdate update,
        CancellationToken cancellationToken = default);
    /// <summary>Moves a subscription to <c>active</c>, <c>suspended</c> or the final <c>archived</c>.</summary>
    Task<Result<SubscriptionModel>> SetStateAsync(
        Guid subscriptionId,
        SubscriptionStatus state,
        CancellationToken cancellationToken = default);
}
