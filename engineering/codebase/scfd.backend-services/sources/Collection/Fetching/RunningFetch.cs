namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds one fetch while it runs: what was asked for, of which host, by which route and how far it is.</summary>
internal sealed class RunningFetch
{
    /// <summary>Gets the caller's request, which carries the outcome back.</summary>
    internal required HttpRequestMessage Request { get; init; }

    internal required FetchRequest Policy { get; init; }

    /// <summary>Gets the lower-case IDNA host, without a trailing dot.</summary>
    internal required string Host { get; init; }

    internal required FetchResourceUsageCounters Counters { get; init; }

    /// <summary>Gets or sets the route the first turn acquired; the fetch releases it however it ends.</summary>
    internal IFetchTransportLease? Route { get; set; }

    /// <summary>Gets the robots answers no cache may keep.</summary>
    internal IDictionary<string, RobotsAnswer> Robots { get; } = new Dictionary<string, RobotsAnswer>(StringComparer.Ordinal);
}
