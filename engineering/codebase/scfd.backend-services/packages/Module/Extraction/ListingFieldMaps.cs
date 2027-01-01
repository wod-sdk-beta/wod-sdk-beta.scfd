using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Holds the host's <see cref="IListingFieldMap"/> maps, keyed by source-fields schema.</summary>
/// <remarks>A later map for the same schema wins; a post whose schema no map names has no listing facts.</remarks>
public sealed class ListingFieldMaps
{
    private readonly Dictionary<string, IListingFieldMap> _maps = new(StringComparer.Ordinal);

    /// <summary>Initializes the set from its maps.</summary>
    /// <param name="maps">The maps, in registration order.</param>
    public ListingFieldMaps(IEnumerable<IListingFieldMap> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);

        foreach (var map in maps)
            _maps[map.FieldSchema] = map;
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

    /// <summary>Finds the map a post's <c>source</c> extra names by its <c>schema</c>, or null.</summary>
    internal (IListingFieldMap Map, JsonElement ContentSource, JsonElement Fields)? Find(PostEnvelope envelope)
    {
        return envelope.Extras.TryGetValue("source", out var source) && source.ValueKind == JsonValueKind.Object
            && source.TryGetProperty("schema", out var schema) && schema.ValueKind == JsonValueKind.String
            && _maps.TryGetValue(schema.GetString()!, out var map)
            && source.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object
                ? (map, source, fields) : null;
    }
}
