using System.Diagnostics;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace Scfd.Tests.Shared;

/// <summary>Waits on a subscription's log, which another transaction can hold back at the snapshot horizon.</summary>
public static class DeliveryPullExtensions
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    /// <summary>Pulls until the page is ready, and fails with the last page it read.</summary>
    /// <param name="delivery">The broker that pulls.</param>
    /// <param name="subscriptionId">The subscription.</param>
    /// <param name="ready">Tells whether the page is the awaited one.</param>
    /// <param name="cursor">Where each pull starts, or null for the start of the log.</param>
    /// <param name="limit">The most events a page holds.</param>
    public static async Task<CursorPage<DeliveryEvent>> PullUntilAsync(
        this IDeliveryBroker delivery,
        Guid subscriptionId,
        Func<CursorPage<DeliveryEvent>, bool> ready,
        string? cursor,
        int limit)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            var page = await delivery.PullAsync(subscriptionId, cursor, limit) switch
            {
                Result<CursorPage<DeliveryEvent>>.Success success => success.Value,
                var failed => throw new InvalidOperationException(((Result<CursorPage<DeliveryEvent>>.Failure)failed).Error.Message),
            };

            if (ready(page)) return page;
            if (elapsed.Elapsed > Limit) throw new TimeoutException($"No awaited page within {Limit}. Last read: {Describe(page)}");

            await Task.Delay(50);
        }
    }

    private static string Describe(CursorPage<DeliveryEvent> page)
    {
        return $"{page.Data.Count} events, has more: {page.HasMore}, next: {page.Next}"
            + string.Concat(page.Data.Select(item => $"; {item.Type} of post {item.PostId} at revision {item.Revision} ({item.Reason})"));
    }
}
