namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Refers to whether a subscription accumulates events.</summary>
public enum SubscriptionStatus
{
    /// <summary>Events accumulate and deliver.</summary>
    Active,

    /// <summary>Events accumulate; pushes wait until it resumes.</summary>
    Suspended,

    /// <summary>Closed; no new events.</summary>
    Archived,
}
