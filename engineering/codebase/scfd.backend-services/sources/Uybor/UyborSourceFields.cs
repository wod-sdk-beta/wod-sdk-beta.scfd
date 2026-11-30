using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Uybor;

/// <summary>The versioned fields of a Uybor Tashkent apartment ad, read from an item of the listing API's catalog. Field
/// names follow the API's own; provider codes (operation, currency, repair, foundation, room) are kept as sent.</summary>
public sealed record UyborSourceFields
{
    /// <summary>The native schema identifier read by SCFD consumers.</summary>
    public const string Schema = "uybor.ad.v1";
    internal const int UrlLimit = 2048;
    internal const int DescriptionLimit = 24000;
    internal const int LabelLimit = 256;
    internal const int ImageLimit = 30;
    internal const int AttributeLimit = 40;
    internal const int AttributeNameLimit = 100;
    internal const int AttributeValueLimit = 500;

    /// <summary>Gets the numeric listing ID (<c>id</c>) as a string.</summary>
    [MaxLength(LabelLimit)] public required string ExternalId { get; init; }
    /// <summary>Gets the public ad page, <c>https://uybor.uz/listings/{id}</c>.</summary>
    [MaxLength(UrlLimit)] public required string Url { get; init; }
    /// <summary>Gets the operation code as sent: <c>rent</c> or <c>sale</c>.</summary>
    [MaxLength(LabelLimit)] public required string OperationType { get; init; }
    /// <summary>Gets the category ID (<c>7</c> is apartments).</summary>
    public long? CategoryId { get; init; }
    /// <summary>Gets the subcategory ID.</summary>
    public long? SubCategoryId { get; init; }
    /// <summary>Gets the seller's own text.</summary>
    [MaxLength(DescriptionLimit)] public string? Description { get; init; }
    /// <summary>Gets the price in the seller's currency.</summary>
    public decimal? Price { get; init; }
    /// <summary>Gets the seller's currency code as sent, such as <c>usd</c> or <c>uzs</c>.</summary>
    [MaxLength(LabelLimit)] public string? PriceCurrency { get; init; }
    /// <summary>Gets the price basis code as sent, such as <c>all</c>.</summary>
    [MaxLength(LabelLimit)] public string? PriceType { get; init; }
    /// <summary>Gets whether the price is open to bargaining.</summary>
    public bool? IsPriceAuction { get; init; }
    /// <summary>Gets the rent period code as sent, such as <c>month</c>; null on a sale.</summary>
    [MaxLength(LabelLimit)] public string? PricePeriodUnit { get; init; }
    /// <summary>Gets the site's som equivalent of the price (<c>priceEquivalent</c>, sent as a decimal string).</summary>
    public decimal? PriceEquivalent { get; init; }
    /// <summary>Gets the price as the site converts it into each currency it offers.</summary>
    public UyborPrices? Prices { get; init; }
    /// <summary>Gets the address line the seller entered.</summary>
    [MaxLength(LabelLimit)] public string? Address { get; init; }
    /// <summary>Gets the country ID.</summary>
    public long? CountryId { get; init; }
    /// <summary>Gets the region ID (<c>13</c> is Tashkent city).</summary>
    public long? RegionId { get; init; }
    /// <summary>Gets the city ID.</summary>
    public long? CityId { get; init; }
    /// <summary>Gets the district ID.</summary>
    public long? DistrictId { get; init; }
    /// <summary>Gets the street ID.</summary>
    public long? StreetId { get; init; }
    /// <summary>Gets the zone (mahalla) ID.</summary>
    public long? ZoneId { get; init; }
    /// <summary>Gets the metro station ID.</summary>
    public long? MetroId { get; init; }
    /// <summary>Gets the residential complex ID.</summary>
    public long? ResidentialComplexId { get; init; }
    /// <summary>Gets the room code as sent, such as <c>2</c> or <c>6+</c>.</summary>
    [MaxLength(LabelLimit)] public string? Room { get; init; }
    /// <summary>Gets the published latitude.</summary>
    public decimal? Lat { get; init; }
    /// <summary>Gets the published longitude.</summary>
    public decimal? Lng { get; init; }
    /// <summary>Gets the total area in square metres.</summary>
    public decimal? Square { get; init; }
    /// <summary>Gets the apartment's floor.</summary>
    public int? Floor { get; init; }
    /// <summary>Gets the number of floors in the building.</summary>
    public int? FloorTotal { get; init; }
    /// <summary>Gets whether the building is a new build.</summary>
    public bool? IsNewBuilding { get; init; }
    /// <summary>Gets the repair code as sent, such as <c>evro</c> or <c>sredniy</c>.</summary>
    [MaxLength(LabelLimit)] public string? Repair { get; init; }
    /// <summary>Gets the wall material code as sent, such as <c>kirpich</c> or <c>blok</c>.</summary>
    [MaxLength(LabelLimit)] public string? Foundation { get; init; }
    /// <summary>Gets the publisher's account ID; the API names no person.</summary>
    public long? UserId { get; init; }
    /// <summary>Gets the moderation status as sent, such as <c>approved</c>.</summary>
    [MaxLength(LabelLimit)] public string? ModerationStatus { get; init; }
    /// <summary>Gets whether the ad is active.</summary>
    public bool? IsActive { get; init; }
    /// <summary>Gets whether the ad holds the VIP promotion.</summary>
    public bool? IsVip { get; init; }
    /// <summary>Gets whether the ad holds the premium promotion.</summary>
    public bool? IsPremium { get; init; }
    /// <summary>Gets whether the ad is marked urgent.</summary>
    public bool? IsUrgently { get; init; }
    /// <summary>Gets the creation instant, which is also the capture's publication time.</summary>
    public DateTimeOffset? CreatedAt { get; init; }
    /// <summary>Gets the last edit instant.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }
    /// <summary>Gets the instant the ad was last raised in the catalog order.</summary>
    public DateTimeOffset? UpAt { get; init; }
    /// <summary>Gets the instant the ad expires.</summary>
    public DateTimeOffset? ExpiredAt { get; init; }
    /// <summary>Gets the instant the urgent mark expires.</summary>
    public DateTimeOffset? UrgentlyExpiredAt { get; init; }
    /// <summary>Gets the instant the verified mark expires.</summary>
    public DateTimeOffset? VerifiedExpiredAt { get; init; }
    /// <summary>Gets the instant the premium promotion expires.</summary>
    public DateTimeOffset? PremiumExpiredAt { get; init; }
    /// <summary>Gets the instant the VIP promotion expires.</summary>
    public DateTimeOffset? VipExpiredAt { get; init; }
    /// <summary>Gets the view count at capture time; it is left out of the content projection.</summary>
    public int? Views { get; init; }
    /// <summary>Gets the click count at capture time; it is left out of the content projection.</summary>
    public int? Clicks { get; init; }
    /// <summary>Gets the favourite count at capture time; it is left out of the content projection.</summary>
    public int? Favorites { get; init; }
    /// <summary>Gets the photos as sent, in the source's order, without duplicates.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<UyborMedia> Media { get; init; }
    /// <summary>Gets the distinct photo URLs.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<string> ImageUrls { get; init; }
    /// <summary>Gets every listing property this version does not type, as <c>property.{name}</c>; an object or array
    /// value is kept as its JSON text.</summary>
    public required IReadOnlyDictionary<string, string> Attributes { get; init; }

    private static readonly JsonSerializerOptions Wire = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private sealed record NativeEnvelope(string Schema, string ParserVersion, UyborSourceFields Fields);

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
        var image = (JsonObject)((JsonObject)fieldProperties["imageUrls"]!)["items"]!;
        image["maxLength"] = UrlLimit;
        image["format"] = "uri";
        var mediaUrl = (JsonObject)((JsonObject)((JsonObject)((JsonObject)fieldProperties["media"]!)["items"]!)["properties"]!)["url"]!;
        mediaUrl["maxLength"] = UrlLimit;
        mediaUrl["format"] = "uri";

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

/// <summary>The price in each currency Uybor converts it into.</summary>
public sealed record UyborPrices
{
    /// <summary>Gets the amount in US dollars.</summary>
    public decimal? Usd { get; init; }
    /// <summary>Gets the amount in Uzbekistani som.</summary>
    public decimal? Uzs { get; init; }
}

/// <summary>One photo of the listing as the API sends it.</summary>
public sealed record UyborMedia
{
    /// <summary>Gets the media ID.</summary>
    public long? Id { get; init; }
    /// <summary>Gets the stored file name.</summary>
    [MaxLength(UyborSourceFields.LabelLimit)] public string? FileName { get; init; }
    /// <summary>Gets the photo URL.</summary>
    [MaxLength(UyborSourceFields.UrlLimit)] public required string Url { get; init; }
}
