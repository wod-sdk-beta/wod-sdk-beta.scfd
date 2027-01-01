using System.Globalization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace Scfd.Api.Subscriptions.Formatters;

/// <summary>Formats a subscription's label and lag, an enum's name and a UTC minute for a verb's report.</summary>
internal static class SubscriptionTextFormatter
{
    internal static string Label(SubscriptionModel subscription)
    {
        return subscription.Name ?? subscription.Id.ToString("D");
    }

    internal static string Lower<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return value.ToString().ToLowerInvariant();
    }

    /// <summary>Formats how many events wait and when the tenant last read: <c>at least 1000 waiting, never read</c>.</summary>
    internal static string Lag(SubscriptionModel subscription)
    {
        return $"{(subscription.HasMorePending ? "at least " : "")}{subscription.Pending ?? 0} waiting, "
            + (subscription.LastReadAtUtc is { } at ? "read " + Time(at) : "never read");
    }

    internal static string Time(DateTimeOffset? at)
    {
        return at?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture) ?? "-";
    }
}
