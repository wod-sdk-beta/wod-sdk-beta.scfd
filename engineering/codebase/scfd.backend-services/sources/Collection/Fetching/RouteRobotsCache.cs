using System.Collections.Concurrent;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds the <c>robots.txt</c> a host answered through one fixed route.</summary>
/// <remarks>In memory; an entry is read and written only under its host's fetch lock.</remarks>
internal sealed class RouteRobotsCache
{
    private readonly ConcurrentDictionary<(string Host, string Route), FetchHostState> entries = new();

    /// <summary>Gets the robots slot of a host on a route; a new slot holds nothing.</summary>
    internal FetchHostState For(string host, string routeKey) => entries.GetOrAdd((host, routeKey), _ => new FetchHostState());
}
