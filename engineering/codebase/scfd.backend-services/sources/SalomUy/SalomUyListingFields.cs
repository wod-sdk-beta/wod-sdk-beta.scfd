using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Represents the native fields of a SalomUy Tashkent resale apartment listing.</summary>
/// <param name="ExternalId">The original listing ID.</param>
/// <param name="Url">The canonical listing page.</param>
/// <param name="Title">The published listing title.</param>
/// <param name="Description">The listing description, if supplied.</param>
/// <param name="PriceAmount">The advertised total price, if supplied.</param>
/// <param name="Currency">The stated currency code, if supplied.</param>
/// <param name="RoomCount">The published room count.</param>
/// <param name="AreaSquareMetres">The total apartment area in square metres.</param>
/// <param name="Floor">The floor of the apartment.</param>
/// <param name="BuildingFloors">The building's total floors.</param>
/// <param name="City">The published city.</param>
/// <param name="District">The published district, when named.</param>
/// <param name="AddressText">The public location label.</param>
/// <param name="PublishedOn">The displayed posting date at calendar-day precision.</param>
/// <param name="ImageUrls">The public photos in gallery order.</param>
public sealed record SalomUyListingFields(
    string ExternalId,
    string Url,
    string Title,
    string? Description,
    decimal? PriceAmount,
    string? Currency,
    int? RoomCount,
    decimal? AreaSquareMetres,
    int? Floor,
    int? BuildingFloors,
    string City,
    string? District,
    string AddressText,
    DateOnly? PublishedOn,
    IReadOnlyList<string> ImageUrls)
{
    /// <summary>Holds the native schema identifier for SalomUy ads.</summary>
    public const string Schema = "salomuy.ad.v1";

    internal const string ParserVersion = "salomuy-html@1";

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerOptions.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private sealed record NativeEnvelope(
        string Schema,
        string ParserVersion,
        SalomUyListingFields Fields);

    /// <summary>Gets the schema exposed by the source capabilities endpoint.</summary>
    public static JsonElement JsonSchema { get; } = BuildSchema();

    internal JsonElement ToEnvelope()
    {
        return JsonSerializer.SerializeToElement(new NativeEnvelope(Schema, ParserVersion, this), Wire);
    }

    private static JsonElement BuildSchema()
    {
        var root = Wire.GetJsonSchemaAsNode(typeof(NativeEnvelope), new() { TreatNullObliviousAsNonNullable = true });
        root["properties"]!["schema"]!["const"] = JsonValue.Create(Schema);
        root["properties"]!["parserVersion"]!["const"] = JsonValue.Create(ParserVersion);

        return JsonSerializer.SerializeToElement(root);
    }
}
