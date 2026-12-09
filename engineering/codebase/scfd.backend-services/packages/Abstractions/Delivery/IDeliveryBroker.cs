using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Registers pull subscriptions and reads their durable, resumable event logs.</summary>
public interface IDeliveryBroker
{
    /// <summary>Subscribes a tenant to an accessible pipeline, or with a selector to Layer 1 tags and sources over one
    /// container, optionally backfilling existing live posts.</summary>
    /// <remarks>
    /// Supply a pipeline and optional filter for a channel subscription, or a selector and name for a selector
    /// subscription. Selector names use lowercase letters, digits and hyphens, must start with a letter or digit,
    /// have a maximum length of 64 and are unique among the tenant's non-archived subscriptions.
    /// Each selector source reference must identify exactly one publisher, source or pipeline.
    /// Supply a start time for <see cref="BackfillModeType.Since"/>.
    /// </remarks>
    Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default);
    /// <summary>Reads subscription metadata.</summary>
    Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
    /// <summary>Lists all subscriptions, or only a specified tenant's subscriptions.</summary>
    Task<Result<IReadOnlyList<SubscriptionModel>>> ListSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default);
    /// <summary>Reads committed events below the transaction snapshot horizon; old cursors replay the same events.</summary>
    Task<Result<CursorPage<DeliveryEvent>>> PullAsync(Guid subscriptionId, string? cursor = null, int limit = 100, CancellationToken cancellationToken = default);
    /// <summary>Replaces a selector subscription's selector and re-judges its window on the same cursor: new matches arrive
    /// as <c>post.new</c>, posts that no longer match as <c>post.unmatched</c>, and posts that match again as
    /// <c>post.changed</c>. A selector equal to the stored one writes nothing.</summary>
    /// <remarks>
    /// The window starts <see cref="SelectorRules.DefaultWindowDays"/> days back by default and reaches at most
    /// <see cref="SelectorRules.MaxWindowDays"/> days back. Posts in the subscription log are also re-evaluated.
    /// </remarks>
    Task<Result<SelectorUpdateModel>> SetSelectorAsync(Guid subscriptionId, SelectorUpdate update, CancellationToken cancellationToken = default);
    /// <summary>Moves a subscription between <c>active</c> and <c>suspended</c>, or to <c>archived</c>, which is final.</summary>
    Task<Result<SubscriptionModel>> SetStateAsync(Guid subscriptionId, SubscriptionStatus state, CancellationToken cancellationToken = default);
}
