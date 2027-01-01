using System.Collections.Concurrent;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds the <c>robots.txt</c> answers a host gave through one fixed route, by origin.</summary>
/// <remarks>In memory; an entry is read and written only under its host's fetch lock.</remarks>
internal sealed class RouteRobotsCache
{
    private readonly ConcurrentDictionary<(string Host, string Route), IDictionary<string, RobotsAnswer>> _entries = new();

    /// <summary>Gets the robots answers of a host's origins on a route; a new route holds none.</summary>
    internal IDictionary<string, RobotsAnswer> For(string host, string routeKey)
    {
        return _entries.GetOrAdd((host, routeKey), _ => new Dictionary<string, RobotsAnswer>(StringComparer.Ordinal));
    }
}
