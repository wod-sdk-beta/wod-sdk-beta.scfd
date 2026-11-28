using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Extraction;

/// <summary>Holds the listing field maps a host's readers declare (<see cref="IListingFieldMap"/>), keyed by source-fields
/// schema, so listing work reads each site's native fields through that site's own reader.</summary>
/// <remarks>A host collects every source adapter that implements <see cref="IListingFieldMap"/> and every map registered on its
/// own; a later map for the same schema wins. A post whose schema no map names has no listing facts, attribute lines or
/// seller.</remarks>
public sealed class ListingFieldMaps
{
    private readonly Dictionary<string, IListingFieldMap> maps = new(StringComparer.Ordinal);

    /// <summary>Initializes the set from its maps.</summary>
    /// <param name="maps">The maps, in registration order.</param>
    public ListingFieldMaps(IEnumerable<IListingFieldMap> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);

        foreach (var map in maps)
            this.maps[map.FieldSchema] = map;
    }

    /// <summary>Gets the set with no maps.</summary>
    public static ListingFieldMaps None { get; } = new([]);

    /// <summary>Registers the host's set once, built from its adapters and maps when first resolved.</summary>
    internal static IServiceCollection TryAddTo(IServiceCollection services)
    {
        services.TryAddSingleton(provider => new ListingFieldMaps(provider.GetServices<ISourceAdapter>().OfType<IListingFieldMap>()
            .Concat(provider.GetServices<IListingFieldMap>())));
        return services;
    }

    /// <summary>Finds the map for a post's native fields: the <c>source</c> extra's string <c>schema</c> names a map and its
    /// <c>fields</c> is an object.</summary>
    internal (IListingFieldMap Map, JsonElement Source, JsonElement Fields)? Find(PostEnvelope envelope) =>
        envelope.Extras.TryGetValue("source", out var source) && source.ValueKind == JsonValueKind.Object
        && source.TryGetProperty("schema", out var schema) && schema.ValueKind == JsonValueKind.String
        && maps.TryGetValue(schema.GetString()!, out var map)
        && source.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object
            ? (map, source, fields) : null;
}
