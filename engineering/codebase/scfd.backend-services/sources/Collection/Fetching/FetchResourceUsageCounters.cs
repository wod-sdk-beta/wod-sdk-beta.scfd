
namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Accumulates one policy fetch's actual transport work, including robots and redirect hops.</summary>
internal sealed class FetchResourceUsageCounters
{
    internal static readonly HttpRequestOptionsKey<FetchResourceUsageCounters> Key = new("Sources.FetchResourceUsage");
    internal long Requests { get; set; }
    internal long Bytes { get; set; }
    /// <summary>Gets or sets whether a request was sent and its reply is not fully read.</summary>
    internal bool IsAwaitingReply { get; set; }
    internal FetchResourceUsage Snapshot() => new() { Requests = Requests, Bytes = Bytes };

    internal static FetchResourceUsage Read(HttpRequestMessage request) => request.Options.TryGetValue(Key, out var resourceUsage) ? resourceUsage.Snapshot() : new();
}
