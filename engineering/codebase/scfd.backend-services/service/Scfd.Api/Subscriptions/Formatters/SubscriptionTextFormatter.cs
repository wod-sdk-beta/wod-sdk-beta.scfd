using System.Globalization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace Scfd.Api.Subscriptions.Formatters;

/// <summary>Formats a subscription's label, an enum's lowercase name and a UTC minute for the stderr report.</summary>
internal static class SubscriptionTextFormatter
{
    internal static string Label(SubscriptionModel subscription) => subscription.Name ?? subscription.Id.ToString("D");

    internal static string Lower<TEnum>(TEnum value) where TEnum : struct, Enum => value.ToString().ToLowerInvariant();

    internal static string Time(DateTimeOffset? at) => at?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture) ?? "-";
}
