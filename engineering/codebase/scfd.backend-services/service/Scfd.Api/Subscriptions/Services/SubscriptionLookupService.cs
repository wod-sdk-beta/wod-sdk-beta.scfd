using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions.Formatters;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Api.Subscriptions.Services;

/// <summary>Finds the tenant and the subscription a <c>subscriptions</c> command names, or refuses it.</summary>
internal sealed class SubscriptionLookupService(
    IDeliveryBroker delivery,
    IRegistrationBroker registry,
    CancellationToken ct)
{
    private IReadOnlyList<TenantModel>? _tenants;

    internal async Task<TenantModel?> FindTenantAsync(string? slug)
    {
        if (slug is null)
            return null;

        return (await TenantsAsync()).SingleOrDefault(tenant => tenant.Slug == slug) ?? throw new VerbRefusal($"No tenant '{slug}'.");
    }

    private async Task<IReadOnlyList<TenantModel>> TenantsAsync()
    {
        return _tenants ??= (await registry.GetAllTenantsAsync(ct)).ValueOrRefuse();
    }

    internal async Task<Dictionary<Guid, string>> SlugsAsync()
    {
        return (await TenantsAsync()).ToDictionary(tenant => tenant.Id, tenant => tenant.Slug);
    }

    /// <summary>Finds the subscription an id or a name denotes; a name takes the non-archived holder.</summary>
    internal async Task<SubscriptionModel> FindAsync(string token, TenantModel? tenant)
    {
        if (Guid.TryParseExact(token, "D", out var id))
        {
            var found = (await delivery.GetSubscriptionAsync(id, ct)).ValueOrRefuse();

            return tenant is not null && found.TenantId != tenant.Id
                ? throw new VerbRefusal($"Subscription {id:D} belongs to another tenant than '{tenant.Slug}'.")
                : found;
        }

        var named = (await delivery.GetAllSubscriptionsAsync(tenant?.Id, ct)).ValueOrRefuse().Where(subscription => subscription.Name == token).ToList();
        var live = named.Where(subscription => subscription.Status != SubscriptionStatus.Archived).ToList();
        var matches = live.Count > 0 ? live : named;
        return matches.Count switch
        {
            0 => throw new VerbRefusal($"No subscription is named '{token}'" + (tenant is null ? "." : $" for tenant '{tenant.Slug}'.")),
            1 => matches[0],
            _ => throw new VerbRefusal($"'{token}' names {matches.Count} subscriptions ({string.Join(", ", matches.Select(match => match.Id.ToString("D")))}); "
                + "name one by its id or add --tenant."),
        };
    }

    /// <summary>Returns the selector of a selector subscription; any other type is refused.</summary>
    internal static SubscriptionSelector RequireSelector(SubscriptionModel subscription)
    {
        return subscription is { Type: SubscriptionType.Selector, Selector: { } selector }
            ? selector
            : throw new VerbRefusal($"Subscription {SubscriptionTextFormatter.Label(subscription)} is a "
                + $"{SubscriptionTextFormatter.Lower(subscription.Type)} subscription, not a selector subscription.");
    }
}
