using System.Globalization;
using System.Text;
using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Client.Reads;

internal static class PostSearchQueryRoute
{
    internal static string Build(RealEstateSearchFilter filter, PostSearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var route = new StringBuilder(RealEstateSearchRoutes.ForType(filter.Type))
            .Append('?').Append(RegistrationRouteConstants.ContainerIdParameter).Append('=').Append(query.ContainerId.ToString("D"));
        Add(nameof(PostSearchQuery.SearchText), query.SearchText);
        Add(nameof(PostSearchQuery.Mode), WireEnum(query.Mode));
        AddIds(nameof(PostSearchSourceFilter.IncludeSourceIds), query.SourceFilter.IncludeSourceIds);
        AddIds(nameof(PostSearchSourceFilter.ExcludeSourceIds), query.SourceFilter.ExcludeSourceIds);
        AddIds(nameof(PostSearchSourceFilter.IncludeSourceGroupIds), query.SourceFilter.IncludeSourceGroupIds);
        AddIds(nameof(PostSearchSourceFilter.ExcludeSourceGroupIds), query.SourceFilter.ExcludeSourceGroupIds);
        Add(nameof(RealEstateSearchFilter.Transaction), WireEnum(filter.Transaction));
        Add(nameof(RealEstateSearchFilter.PropertyUse), WireEnum(filter.PropertyUse));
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

        if (query.IncludeAnswer)
            Add(nameof(PostSearchQuery.IncludeAnswer), "true");

        return route.ToString();

        void Add(string propertyName, string? value, string? prefix = null)
        {
            if (value is null)
                return;

            route.Append('&');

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

    private static string? WireEnum<T>(T? value) where T : struct, Enum =>
        value is { } present ? JsonNamingPolicy.CamelCase.ConvertName(present.ToString()) : null;
}
