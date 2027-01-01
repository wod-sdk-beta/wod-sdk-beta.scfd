using System.Globalization;
using System.Text;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Reads;

internal static class PostSearchQueryRoute
{
    internal static string Build(RealEstateSearchFilter filter, PostSearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var route = new StringBuilder(RealEstateSearchRoutes.ForType(filter.Type));
        Add(nameof(PostSearchQuery.SearchText), query.SearchText);
        Add(nameof(PostSearchQuery.ModeType), WireEnum(query.ModeType));
        AddIds(nameof(PostSearchSourceFilter.IncludeContentSourceIds), query.ContentSourceFilter.IncludeContentSourceIds);
        AddIds(nameof(PostSearchSourceFilter.ExcludeContentSourceIds), query.ContentSourceFilter.ExcludeContentSourceIds);
        AddIds(nameof(PostSearchSourceFilter.IncludeContentPublisherIds), query.ContentSourceFilter.IncludeContentPublisherIds);
        AddIds(nameof(PostSearchSourceFilter.ExcludeContentPublisherIds), query.ContentSourceFilter.ExcludeContentPublisherIds);
        Add(nameof(RealEstateSearchFilter.TransactionType), WireEnum(filter.TransactionType));
        Add(nameof(RealEstateSearchFilter.PropertyUseType), WireEnum(filter.PropertyUseType));
        Add(nameof(PostSearchQuery.Tag), query.Tag);

        if (query.DateFilter is { } date)
        {
            var prefix = JsonNamingPolicy.CamelCase.ConvertName(nameof(PostSearchQuery.DateFilter));
            Add(nameof(PostSearchDateFilter.Type), WireEnum(date.Type) ?? "", prefix);
            Add(nameof(PostSearchDateFilter.Start), date.Start?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), prefix);
            Add(nameof(PostSearchDateFilter.End), date.End?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), prefix);
        }

        Add(nameof(PostSearchQuery.PageSize), query.PageSize.ToString(CultureInfo.InvariantCulture));
        Add(nameof(PostSearchQuery.PageToken), query.PageToken.ToString(CultureInfo.InvariantCulture));
        Add(nameof(PostSearchQuery.SearchId), query.SearchId?.ToString("D"));

        if (query.ShouldIncludeAnswer)
            Add(nameof(PostSearchQuery.ShouldIncludeAnswer), "true");

        return route.ToString();

        void Add(
            string propertyName,
            string? value,
            string? prefix = null)
        {
            if (value is null)
                return;

            route.Append(route.ToString().Contains('?') ? '&' : '?');

            if (prefix is not null)
                route.Append(prefix).Append('.');

            route.Append(JsonNamingPolicy.CamelCase.ConvertName(propertyName)).Append('=').Append(Uri.EscapeDataString(value));
        }

        void AddIds(string propertyName, IReadOnlyList<Guid> ids)
        {
            foreach (var id in ids)
                Add(propertyName, id.ToString("D"));
        }
    }

    private static string? WireEnum<T>(T? value) where T : struct, Enum
    {
        return value is { } present ? JsonNamingPolicy.CamelCase.ConvertName(present.ToString()) : null;
    }
}
