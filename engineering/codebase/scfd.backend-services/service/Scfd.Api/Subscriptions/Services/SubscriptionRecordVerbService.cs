using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions.Formatters;
using Scfd.Api.Subscriptions.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace Scfd.Api.Subscriptions.Services;

/// <summary>Answers the <c>subscriptions</c> commands on the records: list, show and state.</summary>
internal sealed class SubscriptionRecordVerbService(
    IDeliveryBroker delivery,
    SubscriptionLookupService lookup,
    TextWriter error,
    CancellationToken ct)
{
    internal async Task<object> GetAllAsync(SubscriptionsRequest request)
    {
        var tenant = await lookup.FindTenantAsync(request.Tenant);
        var all = (await delivery.GetAllSubscriptionsAsync(tenant?.Id, ct)).ValueOrRefuse();
        var slugs = await lookup.SlugsAsync();
        foreach (var subscription in all)
            await error.WriteLineAsync(Row(subscription));
        await error.WriteLineAsync($"{all.Count} subscription(s)");

        return new
        {
            subscriptions = all.Select(subscription => new
            {
                id = subscription.Id,
                tenant = slugs.GetValueOrDefault(subscription.TenantId),
                type = subscription.Type,
                name = subscription.Name,
                filterKey = subscription.FilterKey,
                selectorVersion = subscription.SelectorVersion,
                pipelineId = subscription.PipelineId,
                schema = subscription.Schema,
                status = subscription.Status,
                createdAtUtc = subscription.CreatedAtUtc,
                lastReadAtUtc = subscription.LastReadAtUtc,
                pending = subscription.Pending,
                hasMorePending = subscription.HasMorePending,
                oldestPendingAtUtc = subscription.OldestPendingAtUtc,
            }).ToArray(),
        };
    }

    internal async Task<object> ShowAsync(SubscriptionModel subscription)
    {
        await error.WriteLineAsync(Row(subscription));

        return new { tenant = (await lookup.SlugsAsync()).GetValueOrDefault(subscription.TenantId), subscription };
    }

    internal async Task<object> StateAsync(SubscriptionModel subscription, SubscriptionStatus wanted)
    {
        var moved = (await delivery.SetStateAsync(subscription.Id, wanted, ct)).ValueOrRefuse();
        string label = SubscriptionTextFormatter.Label(subscription);
        string status = SubscriptionTextFormatter.Lower(moved.Status);
        await error.WriteLineAsync(subscription.Status == moved.Status
            ? $"{label}: already {status}"
            : $"{label}: {SubscriptionTextFormatter.Lower(subscription.Status)} -> {status}");

        return new { subscriptionId = moved.Id, name = moved.Name, type = moved.Type, status = moved.Status };
    }

    private static string Row(SubscriptionModel subscription)
    {
        return $"{subscription.Id:D} {SubscriptionTextFormatter.Lower(subscription.Type)} {subscription.Name ?? "-"} "
            + $"{(subscription.Type == SubscriptionType.Selector ? $"selector v{subscription.SelectorVersion}" : subscription.FilterKey ?? "-")} "
            + $"{SubscriptionTextFormatter.Lower(subscription.Status)} {SubscriptionTextFormatter.Lag(subscription)}";
    }
}
