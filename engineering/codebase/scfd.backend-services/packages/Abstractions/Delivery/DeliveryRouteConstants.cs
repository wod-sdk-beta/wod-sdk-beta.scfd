namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the HTTP routes of subscriptions and pull delivery, shared by the service and the client.</summary>
public static class DeliveryRouteConstants
{
    /// <summary>Holds the subscription collection route.</summary>
    public const string Subscriptions = "api/subscriptions";

    /// <summary>Holds the route that previews a selector over the stored posts.</summary>
    public const string SubscriptionPreview = Subscriptions + "/preview";

    /// <summary>Holds a subscription's event log, under <c>api/subscriptions/{subscriptionId}</c>.</summary>
    public const string Events = "events";

    /// <summary>Holds a subscription's selector, under <c>api/subscriptions/{subscriptionId}</c>.</summary>
    public const string Selector = "selector";

    /// <summary>Holds a subscription's state, under <c>api/subscriptions/{subscriptionId}</c>.</summary>
    public const string State = "state";

    /// <summary>Holds the query parameter that names a tenant.</summary>
    public const string TenantIdParameter = "tenantId";

    /// <summary>Holds the query parameter that keeps the subscriptions of one <c>context.catalog</c>.</summary>
    public const string CatalogParameter = "context.catalog";

    /// <summary>Holds the query parameter that continues an event log.</summary>
    public const string CursorParameter = "cursor";

    /// <summary>Holds the query parameter that caps a page.</summary>
    public const string LimitParameter = "limit";
}
