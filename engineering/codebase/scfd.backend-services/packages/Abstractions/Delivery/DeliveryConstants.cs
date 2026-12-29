namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the limits of subscription requests; a selector's are in <see cref="SelectorRules"/>.</summary>
public static class DeliveryConstants
{
    /// <summary>Holds the most routing context pairs a subscription carries.</summary>
    public const int MaxContextPairs = 64;

    /// <summary>Holds the longest routing context key of a subscription.</summary>
    public const int MaxContextKeyLength = 256;

    /// <summary>Holds the longest routing context value of a subscription.</summary>
    public const int MaxContextValueLength = 4096;

    /// <summary>Holds the longest post filter key.</summary>
    public const int MaxFilterKeyLength = 200;

    /// <summary>Holds the longest name of who changed a selector.</summary>
    public const int MaxUpdatedByLength = 200;

    /// <summary>Holds the most events one pull returns.</summary>
    public const int MaxPullLimit = 500;

    /// <summary>Holds the most waiting events a subscription read counts.</summary>
    public const int MaxPendingCount = 1000;

    /// <summary>Holds the most sample matches a preview returns.</summary>
    public const int MaxPreviewSamples = 50;
}
