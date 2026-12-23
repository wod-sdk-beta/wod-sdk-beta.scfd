
namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds one policy fetch's progress and its transport work, robots and redirect hops included.</summary>
internal sealed class FetchResourceUsageCounters
{
    internal static readonly HttpRequestOptionsKey<FetchResourceUsageCounters> Key = new("Sources.FetchResourceUsage");
    internal long Requests { get; set; }
    internal long Bytes { get; set; }
    /// <summary>Gets when the fetch began; its deadline counts from here.</summary>
    internal DateTimeOffset ArrivedAt { get; init; }
    /// <summary>Gets or sets the clock timestamp at which the request still being answered was sent, if any is.</summary>
    internal long? SentAt { get; set; }
    /// <summary>Gets or sets whether another fetch would have to send a request again that this one sent.</summary>
    internal bool IsCommitted { get; set; }
    /// <summary>Gets or sets the host's next start as the fetch last saw it under the lock.</summary>
    internal DateTimeOffset? NextStartAt { get; set; }
    internal FetchResourceUsage Snapshot() => new() { Requests = Requests, Bytes = Bytes };

    internal static FetchResourceUsage Read(HttpRequestMessage request) => request.Options.TryGetValue(Key, out var resourceUsage) ? resourceUsage.Snapshot() : new();
}
