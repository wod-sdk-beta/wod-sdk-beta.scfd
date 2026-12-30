using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions.Formatters;
using Scfd.Api.Subscriptions.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

namespace Scfd.Api.Subscriptions.Services;

/// <summary>Answers the <c>subscriptions</c> commands on a selector and its log: selector and adopt.</summary>
internal sealed class SubscriptionSelectorVerbService(
    IServiceProvider services,
    IDeliveryBroker delivery,
    TextWriter error,
    CancellationToken ct)
{
    private const string DefaultBy = "operator";

    internal async Task<object> SelectorAsync(
        SubscriptionModel subscription,
        SubscriptionSelector stored,
        SubscriptionsRequest request)
    {
        string label = SubscriptionTextFormatter.Label(subscription);

        if (request.Set is not { } wanted)
        {
            await error.WriteLineAsync($"{label}: selector v{subscription.SelectorVersion}");

            return new { subscriptionId = subscription.Id, name = subscription.Name, selectorVersion = subscription.SelectorVersion, selector = stored };
        }

        var change = (await delivery.SetSelectorAsync(subscription.Id,
            new SelectorUpdate { Selector = wanted, WindowSinceUtc = request.Since, UpdatedBy = request.By ?? DefaultBy }, ct)).ValueOrRefuse();
        int version = change.Subscription.SelectorVersion ?? 0;
        await error.WriteLineAsync(change.IsUpdated
            ? $"{label}: selector changed to v{version}; window since {SubscriptionTextFormatter.Time(change.WindowSinceUtc)}: "
                + $"{change.Considered} considered, {change.NewMatches} new, "
                + $"{change.Unmatched} unmatched, {change.Rematched} rematched, {change.Pending} pending"
            : $"{label}: selector unchanged at v{version}; nothing written");

        return new
        {
            subscriptionId = subscription.Id,
            name = subscription.Name,
            selectorVersion = version,
            isUpdated = change.IsUpdated,
            windowSinceUtc = change.WindowSinceUtc,
            considered = change.Considered,
            newMatches = change.NewMatches,
            unmatched = change.Unmatched,
            rematched = change.Rematched,
            pending = change.Pending,
        };
    }

    internal async Task<object> AdoptAsync(SubscriptionModel into, SubscriptionsRequest request)
    {
        SubscriptionLookupService.RequireSelector(into);
        var operations = services.GetRequiredService<ISubscriptionOperationsBroker>();
        var adopted = (await operations.AdoptAsync(new SelectorAdoptRequest
        {
            IntoSubscriptionId = into.Id,
            FromSubscriptionIds = request.From,
            IsDryRun = request.IsDryRun,
        }, ct)).ValueOrRefuse();

        string label = SubscriptionTextFormatter.Label(into);
        await error.WriteLineAsync($"{label} adopts from {request.From.Count} subscription(s){(adopted.IsDryRun ? " (dry run, nothing written)" : "")}: "
            + $"{adopted.Considered} considered, {adopted.AlreadyHeld} already held, {adopted.Unmatched} unmatched, {adopted.New} new, {adopted.Pending} pending");

        return new
        {
            into = label,
            intoId = into.Id,
            from = request.From,
            considered = adopted.Considered,
            alreadyHeld = adopted.AlreadyHeld,
            unmatched = adopted.Unmatched,
            @new = adopted.New,
            pending = adopted.Pending,
            isDryRun = adopted.IsDryRun,
        };
    }
}
