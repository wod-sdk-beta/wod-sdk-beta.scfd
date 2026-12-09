using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realt24;

/// <summary>Represents the native fields of a Realt24 Tashkent apartment ad.</summary>
public sealed record Realt24SourceFields
{
    /// <summary>Holds the native schema identifier for Realt24 ads.</summary>
    public const string Schema = "realt24.ad.v1";
    internal const int IdLimit = 128;
    internal const int UrlLimit = 2048;
    internal const int TitleLimit = 500;
    internal const int DescriptionLimit = 24000;
    internal const int LabelLimit = 256;
    internal const int DateTextLimit = 80;
    internal const int ImageLimit = 30;
    internal const int MetroLimit = 10;
    internal const int AttributeLimit = 40;
    internal const int AttributeNameLimit = 100;
    internal const int AttributeValueLimit = 500;

    /// <summary>Gets the numeric ad ID as a string.</summary>
    [MaxLength(IdLimit)] public required string ExternalId { get; init; }
    /// <summary>Gets the canonical ad URL.</summary>
    [MaxLength(UrlLimit)] public required string Url { get; init; }
    /// <summary>Gets the language the page was rendered in, when known.</summary>
    public Realt24LocaleType? LocaleType { get; init; }
    /// <summary>Gets the ad title (<c>name</c>).</summary>
    [MaxLength(TitleLimit)] public required string Title { get; init; }
    /// <summary>Gets the alternative title the source supplies (<c>secondaryName</c>).</summary>
    [MaxLength(TitleLimit)] public string? SecondaryTitle { get; init; }
    /// <summary>Gets the full description the seller wrote.</summary>
    [MaxLength(DescriptionLimit)] public string? Description { get; init; }
    /// <summary>Gets the ad's status key, such as <c>active</c>.</summary>
    [MaxLength(LabelLimit)] public string? Status { get; init; }
    /// <summary>Gets the transaction category (<c>categoryType.key</c>).</summary>
    public required Realt24TransactionType TransactionType { get; init; }
    /// <summary>Gets the category key, such as <c>rentresidential</c>.</summary>
    [MaxLength(LabelLimit)] public string? CategoryKey { get; init; }
    /// <summary>Gets the subcategory key: <c>flatrent</c>, <c>secondaryflatsale</c> or <c>newbuildingflatsale</c>.</summary>
    [MaxLength(LabelLimit)] public required string SubCategoryKey { get; init; }
    /// <summary>Gets the subcategory label in the page language.</summary>
    [MaxLength(LabelLimit)] public string? SubCategoryName { get; init; }
    /// <summary>Gets the price in the currency the seller chose.</summary>
    public decimal? PriceAmount { get; init; }
    /// <summary>Gets the currency the seller chose.</summary>
    public Realt24CurrencyType? CurrencyType { get; init; }
    /// <summary>Gets the price as the source converts it into each currency it offers.</summary>
    public Realt24Prices? Prices { get; init; }
    /// <summary>Gets the price per unit, such as per square metre on a sale, in each currency.</summary>
    public Realt24Prices? PricesPerUnit { get; init; }
    /// <summary>Gets the source's price unit key, when the price is per unit.</summary>
    [MaxLength(LabelLimit)] public string? PriceUnit { get; init; }
    /// <summary>Gets the source's <c>isCommissioned</c> flag, whose meaning the source does not label.</summary>
    public bool? IsCommissioned { get; init; }
    /// <summary>Gets the total area in square metres (attribute 1).</summary>
    public decimal? AreaSquareMetres { get; init; }
    /// <summary>Gets the room count (attribute 8).</summary>
    public int? RoomCount { get; init; }
    /// <summary>Gets the apartment's floor (attribute 17).</summary>
    public int? Floor { get; init; }
    /// <summary>Gets the number of floors in the building (attribute 19).</summary>
    public int? BuildingFloors { get; init; }
    /// <summary>Gets the ceiling height in metres (attribute 20).</summary>
    public decimal? CeilingHeightMetres { get; init; }
    /// <summary>Gets the city, the first part of the full address.</summary>
    [MaxLength(LabelLimit)] public string? City { get; init; }
    /// <summary>Gets the district part of the full address.</summary>
    [MaxLength(LabelLimit)] public string? District { get; init; }
    /// <summary>Gets the street or neighbourhood (<c>address.area</c>).</summary>
    [MaxLength(LabelLimit)] public string? Street { get; init; }
    /// <summary>Gets the house number.</summary>
    [MaxLength(LabelLimit)] public string? House { get; init; }
    /// <summary>Gets the full address as published.</summary>
    [MaxLength(LabelLimit)] public string? AddressText { get; init; }
    /// <summary>Gets the route key of the place the ad is filed under, such as a metro station or district.</summary>
    [MaxLength(LabelLimit)] public string? LocationRouteKey { get; init; }
    /// <summary>Gets the kind of that place, such as <c>Metro</c> or <c>District</c>.</summary>
    [MaxLength(LabelLimit)] public string? LocationTypeKey { get; init; }
    /// <summary>Gets the published latitude.</summary>
    public decimal? Latitude { get; init; }
    /// <summary>Gets the published longitude.</summary>
    public decimal? Longitude { get; init; }
    /// <summary>Gets the nearby metro stations and their distances.</summary>
    [MaxLength(MetroLimit)] public required IReadOnlyList<Realt24Metro> Metros { get; init; }
    /// <summary>Gets the publisher's account ID.</summary>
    [MaxLength(IdLimit)] public string? SellerId { get; init; }
    /// <summary>Gets the publisher's role key, such as <c>owner</c> or <c>broker</c>.</summary>
    [MaxLength(LabelLimit)] public string? SellerRole { get; init; }
    /// <summary>Gets the publisher's role label in the page language.</summary>
    [MaxLength(LabelLimit)] public string? SellerRoleName { get; init; }
    /// <summary>Gets the publisher's public display name.</summary>
    [MaxLength(LabelLimit)] public string? SellerName { get; init; }
    /// <summary>Gets whether the ad publishes a phone number; the number itself stays out of the envelope.</summary>
    public bool HasPhone { get; init; }
    /// <summary>Gets the video link.</summary>
    [MaxLength(UrlLimit)] public string? VideoUrl { get; init; }
    /// <summary>Gets the view count at capture time; it is left out of the content projection.</summary>
    public int? ViewCount { get; init; }
    /// <summary>Gets the promotion tariff key, when the ad is promoted.</summary>
    [MaxLength(LabelLimit)] public string? TariffKey { get; init; }
    /// <summary>Gets the displayed "added" date label.</summary>
    [MaxLength(DateTextLimit)] public string? PostedAtText { get; init; }
    /// <summary>Gets the publication instant (<c>publishedAt</c>, else <c>createdAt</c>).</summary>
    public DateTimeOffset? PublishedAtUtc { get; init; }
    /// <summary>Gets the creation instant.</summary>
    public DateTimeOffset? CreatedAtUtc { get; init; }
    /// <summary>Gets the last update instant.</summary>
    public DateTimeOffset? UpdatedAtUtc { get; init; }
    /// <summary>Gets the distinct original photo URLs.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<string> ImageUrls { get; init; }
    /// <summary>Gets the distinct original floor plan URLs.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<string> LayoutImageUrls { get; init; }
    /// <summary>Gets every published characteristic by its label, plus any ad property this version does not type.</summary>
    public required IReadOnlyDictionary<string, string> Attributes { get; init; }

    private static readonly JsonSerializerOptions Wire = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record NativeEnvelope(string Schema, string ParserVersion, Realt24SourceFields Fields);

    /// <summary>Gets the envelope's JSON Schema, built from the same contract that serializes captures.</summary>
    public static JsonElement JsonSchema { get; } = BuildSchema();

    /// <summary>Serializes the declared fields, including nulls for unpublished values.</summary>
    /// <param name="parserVersion">The implementation that produced this reading.</param>
    public JsonElement ToEnvelope(string parserVersion) =>
        JsonSerializer.SerializeToElement(new NativeEnvelope(Schema, parserVersion, this), Wire);

    private static JsonElement BuildSchema()
    {
        var root = (JsonObject)Wire.GetJsonSchemaAsNode(typeof(NativeEnvelope), new()
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, node) =>
            {
                if (node is JsonObject field && context.PropertyInfo is { } property
                    && property.AttributeProvider?.GetCustomAttributes(typeof(MaxLengthAttribute), true).FirstOrDefault() is MaxLengthAttribute limit)
                    field[property.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(property.PropertyType)
                        ? "maxItems" : "maxLength"] = limit.Length;

                return node;
            },
        });
        root["$schema"] = "https://json-schema.org/draft/2020-12/schema";
        var properties = (JsonObject)root["properties"]!;
        ((JsonObject)properties["schema"]!)["const"] = Schema;
        var fields = (JsonObject)properties["fields"]!;
        var fieldProperties = (JsonObject)fields["properties"]!;
        fields["required"] = new JsonArray(fieldProperties.Select(p => (JsonNode)JsonValue.Create(p.Key)!).ToArray());
        ((JsonObject)fieldProperties["externalId"]!)["pattern"] = "^[0-9]+$";
        ((JsonObject)fieldProperties["url"]!)["format"] = "uri";
        ((JsonObject)fieldProperties["areaSquareMetres"]!)["exclusiveMinimum"] = 0;
        ((JsonObject)fieldProperties["roomCount"]!)["minimum"] = 0;
        ((JsonObject)fieldProperties["buildingFloors"]!)["minimum"] = 1;
        foreach (var list in new[] { "imageUrls", "layoutImageUrls" })
        {
            var image = (JsonObject)((JsonObject)fieldProperties[list]!)["items"]!;
            image["maxLength"] = UrlLimit;
            image["format"] = "uri";
        }

        var attributes = (JsonObject)fieldProperties["attributes"]!;
        attributes["maxProperties"] = AttributeLimit;
        attributes["propertyNames"] = new JsonObject { ["maxLength"] = AttributeNameLimit };
        ((JsonObject)attributes["additionalProperties"]!)["maxLength"] = AttributeValueLimit;
        return JsonSerializer.SerializeToElement(root);
    }

    internal static string? ReadText(string? value, int limit)
    {
        var text = value?.Replace("\0", "�", StringComparison.Ordinal).Trim();

        if (string.IsNullOrEmpty(text))
            return null;
        if (text.Length <= limit)
            return text;

        return text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }
}

/// <summary>Represents the prices Realt24 lists by currency.</summary>
public sealed record Realt24Prices
{
    /// <summary>Gets the amount in Uzbekistani som.</summary>
    public decimal? Uzs { get; init; }
    /// <summary>Gets the amount in US dollars.</summary>
    public decimal? Usd { get; init; }
    /// <summary>Gets the amount in euros.</summary>
    public decimal? Eur { get; init; }
    /// <summary>Gets the amount in Russian roubles.</summary>
    public decimal? Rub { get; init; }
}

/// <summary>Represents a metro station listed near a Realt24 property.</summary>
public sealed record Realt24Metro
{
    /// <summary>Gets the station key.</summary>
    [MaxLength(Realt24SourceFields.LabelLimit)] public required string Key { get; init; }
    /// <summary>Gets the station name in the page language.</summary>
    [MaxLength(Realt24SourceFields.LabelLimit)] public string? Name { get; init; }
    /// <summary>Gets the metro line's route key.</summary>
    [MaxLength(Realt24SourceFields.LabelLimit)] public string? LineKey { get; init; }
    /// <summary>Gets the published distance in metres.</summary>
    public int? DistanceMetres { get; init; }
}

/// <summary>The page languages Realt24 renders.</summary>
public enum Realt24LocaleType
{
    /// <summary>Uzbek (Latin), the default.</summary>
    Uz,
    /// <summary>Russian.</summary>
    Ru,
}

/// <summary>The transaction categories the reader keeps.</summary>
public enum Realt24TransactionType
{
    /// <summary>Long-term rent (<c>rent</c>).</summary>
    Rent,
    /// <summary>Sale (<c>sale</c>).</summary>
    Sale,
}

/// <summary>The currencies Realt24 prices in.</summary>
public enum Realt24CurrencyType
{
    /// <summary>US dollar.</summary>
    [JsonStringEnumMemberName("USD")]
    Usd,
    /// <summary>Uzbekistani som.</summary>
    [JsonStringEnumMemberName("UZS")]
    Uzs,
    /// <summary>Euro.</summary>
    [JsonStringEnumMemberName("EUR")]
    Eur,
    /// <summary>Russian rouble.</summary>
    [JsonStringEnumMemberName("RUB")]
    Rub,
}
