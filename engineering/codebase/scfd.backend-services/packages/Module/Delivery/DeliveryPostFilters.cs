using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Resolves a subscription's filter without allowing unavailable or failed filters to admit posts.</summary>
/// <remarks>A filter that throws decides nothing, so its subscriptions withhold the post; the failure is logged as a warning
/// with the filter key and the exception, at most once per key per minute across every owner, since the owners are scoped.</remarks>
internal sealed class DeliveryPostFilters(IEnumerable<IDeliveryPostFilter> filters, ILogger? logger = null, TimeProvider? time = null)
{
    private static readonly long FailureLogInterval = TimeSpan.FromMinutes(1).Ticks;

    // Keyed by registered filter keys only, so it stays as small as the filter set.
    private static readonly ConcurrentDictionary<string, long> LastFailureLogged = new(StringComparer.Ordinal);

    private readonly Dictionary<string, IDeliveryPostFilter> byKey = filters.ToDictionary(filter => filter.Key, StringComparer.Ordinal);

    internal bool HasMatch(string key) => byKey.ContainsKey(key) || DeliveryTagFilter.IsValid(key);

    internal bool IsMatch(string? key, PostEnvelope envelope) => IsPassing(key, envelope) == true;

    /// <summary>Tells whether the post passes, fails, or cannot be judged because the filter is absent or threw.</summary>
    internal bool? IsPassing(string? key, PostEnvelope envelope)
    {
        if (key is null) return true;
        if (!byKey.TryGetValue(key, out var filter)) return DeliveryTagFilter.IsValid(key) ? DeliveryTagFilter.IsMatch(key, envelope) : null;

        try { return filter.IsMatch(envelope); }
        catch (Exception exception)
        {
            LogFailure(key, exception);
            return null;
        }
    }

    /// <summary>Tells whether the filter withholds the <c>post.changed</c> of a revision that only moved the post's tags.</summary>
    internal bool ShouldIgnoreTagOnlyUpdate(string? key) => key is not null && byKey.TryGetValue(key, out var filter) && filter.ShouldIgnoreTagOnlyUpdate;

    internal static bool IsLifecycle(DeliveryEventType type) => type is DeliveryEventType.LinkState or DeliveryEventType.PostMerged
        or DeliveryEventType.PostUnmerged or DeliveryEventType.PostPurged or DeliveryEventType.PostRelisted
        or DeliveryEventType.PostUnmatched;

    private void LogFailure(string key, Exception exception)
    {
        if (logger is null || !logger.IsEnabled(LogLevel.Warning)) return;

        long now = (time ?? TimeProvider.System).GetUtcNow().UtcTicks;

        while (true)
        {
            if (!LastFailureLogged.TryGetValue(key, out long last))
            {
                if (LastFailureLogged.TryAdd(key, now)) break;
                continue;
            }

            // Owners on another clock (a test's) may read an earlier time; any gap of a minute either way logs again.
            if (Math.Abs(now - last) < FailureLogInterval) return;
            if (LastFailureLogged.TryUpdate(key, now, last)) break;
        }

        logger.LogWarning(exception, "Delivery post filter {FilterKey} threw; posts it cannot judge are withheld from its subscriptions", key);
    }
}
