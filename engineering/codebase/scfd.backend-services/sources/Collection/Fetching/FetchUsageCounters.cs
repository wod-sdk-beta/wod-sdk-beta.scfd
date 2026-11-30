
namespace WoW.Two.Sdk.Beta.Be.Sources.Fetching;

/// <summary>Accumulates one policy fetch's actual transport work, including robots and redirect hops.</summary>
internal sealed class FetchUsageCounters
{
    internal static readonly HttpRequestOptionsKey<FetchUsageCounters> Key = new("Sources.FetchUsage");
    internal long Requests { get; set; }
    internal long Bytes { get; set; }
    internal FetchUsage Snapshot() => new() { Requests = Requests, Bytes = Bytes };

    internal static FetchUsage Read(HttpRequestMessage request) => request.Options.TryGetValue(Key, out var usage) ? usage.Snapshot() : new();
}
