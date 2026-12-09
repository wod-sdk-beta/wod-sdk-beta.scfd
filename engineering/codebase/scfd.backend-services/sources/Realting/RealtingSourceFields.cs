using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Represents the native fields of a Realting property ad.</summary>
/// <remarks>Every field the ad shows in its JSON-LD, its location and parameter blocks, its header and its price history has
/// a typed slot, null when the ad leaves it out. Parameter labels without a typed slot stay in <see cref="Attributes"/>.</remarks>
public sealed record RealtingSourceFields
{
    /// <summary>Holds the native schema identifier for Realting ads.</summary>
    public const string Schema = "realting.ad.v1";
    internal const int IdLimit = 32;
    internal const int UrlLimit = 2048;
    internal const int TitleLimit = 500;
    internal const int DescriptionLimit = 24000;
    internal const int LabelLimit = 256;
    internal const int PriceTextLimit = 128;
    internal const int CodeLimit = 64;
    internal const int ImageLimit = 100;
    internal const int PriceHistoryLimit = 100;
    internal const int FeatureLimit = 100;
    internal const int CurrencyLimit = 8;
    internal const int AttributeLimit = 60;
    internal const int AttributeNameLimit = 100;
    internal const int AttributeValueLimit = 500;

    /// <summary>Gets the numeric property ID from the ad URL, kept as text.</summary>
    [MaxLength(IdLimit)] public required string ExternalId { get; init; }
    /// <summary>Gets the ad URL that was read.</summary>
    [MaxLength(UrlLimit)] public required string Url { get; init; }
    /// <summary>Gets the page language, such as <c>ru</c>.</summary>
    [MaxLength(CodeLimit)] public string? Locale { get; init; }
    /// <summary>Gets the transaction the ad URL belongs to.</summary>
    public required RealtingDealType DealType { get; init; }
    /// <summary>Gets the site's own listing category, such as <c>sale</c> or <c>long-term-rental</c>.</summary>
    [MaxLength(CodeLimit)] public string? ListingCategory { get; init; }
    /// <summary>Gets the site's own property kind, such as <c>apartment</c>, <c>house</c> or <c>office</c>.</summary>
    [MaxLength(CodeLimit)] public string? PropertyKind { get; init; }
    /// <summary>Gets the schema.org type of the JSON-LD property node, such as <c>Apartment</c>.</summary>
    [MaxLength(CodeLimit)] public string? SchemaType { get; init; }
    /// <summary>Gets the published title.</summary>
    [MaxLength(TitleLimit)] public required string Title { get; init; }
    /// <summary>Gets the full displayed description, line breaks kept.</summary>
    [MaxLength(DescriptionLimit)] public string? Description { get; init; }
    /// <summary>Gets the price as the header shows it, such as <c>$1 800</c>.</summary>
    [MaxLength(PriceTextLimit)] public string? PriceText { get; init; }
    /// <summary>Gets the offer amount in <see cref="Currency"/>.</summary>
    public decimal? PriceAmount { get; init; }
    /// <summary>Gets the ISO 4217 code of <see cref="PriceAmount"/>.</summary>
    [MaxLength(3)] public string? Currency { get; init; }
    /// <summary>Gets the period label beside the price, such as <c>в месяц</c>.</summary>
    [MaxLength(LabelLimit)] public string? PricePeriodText { get; init; }
    /// <summary>Gets the header price in each display currency, keyed by ISO code, at the site's rate of the day.</summary>
    [MaxLength(CurrencyLimit)] public required IReadOnlyDictionary<string, string> PriceByCurrency { get; init; }
    /// <summary>Gets the displayed price per square metre, such as <c>$1 500/м²</c>.</summary>
    [MaxLength(PriceTextLimit)] public string? PricePerSquareMetreText { get; init; }
    /// <summary>Gets the price per square metre in US dollars.</summary>
    public decimal? PricePerSquareMetreUsd { get; init; }
    /// <summary>Gets the price history, newest first, as the price dropdown lists it.</summary>
    [MaxLength(PriceHistoryLimit)] public required IReadOnlyList<RealtingPricePoint> PriceHistory { get; init; }
    /// <summary>Gets the total area in square metres.</summary>
    public decimal? AreaSquareMetres { get; init; }
    /// <summary>Gets the living area in square metres.</summary>
    public decimal? LivingAreaSquareMetres { get; init; }
    /// <summary>Gets the number of rooms.</summary>
    public int? RoomCount { get; init; }
    /// <summary>Gets the number of bedrooms.</summary>
    public int? BedroomCount { get; init; }
    /// <summary>Gets the number of bathrooms.</summary>
    public int? BathroomCount { get; init; }
    /// <summary>Gets the floor of the property.</summary>
    public int? Floor { get; init; }
    /// <summary>Gets the number of floors in the building.</summary>
    public int? BuildingFloors { get; init; }
    /// <summary>Gets the year the building was completed.</summary>
    public int? YearBuilt { get; init; }
    /// <summary>Gets the ISO country code from the JSON-LD address.</summary>
    [MaxLength(2)] public string? CountryCode { get; init; }
    /// <summary>Gets the country label.</summary>
    [MaxLength(LabelLimit)] public string? Country { get; init; }
    /// <summary>Gets the city label.</summary>
    [MaxLength(LabelLimit)] public string? City { get; init; }
    /// <summary>Gets the district label.</summary>
    [MaxLength(LabelLimit)] public string? District { get; init; }
    /// <summary>Gets the street address.</summary>
    [MaxLength(LabelLimit)] public string? StreetAddress { get; init; }
    /// <summary>Gets the nearest metro label with its distance, such as <c>Shahriston (~ 1000 м)</c>.</summary>
    [MaxLength(LabelLimit)] public string? Metro { get; init; }
    /// <summary>Gets the address line under the title, such as <c>Узбекистан, Ташкент</c>.</summary>
    [MaxLength(LabelLimit)] public string? AddressLine { get; init; }
    /// <summary>Gets the latitude of the map marker.</summary>
    public double? Latitude { get; init; }
    /// <summary>Gets the longitude of the map marker.</summary>
    public double? Longitude { get; init; }
    /// <summary>Gets the site's location ID for the ad.</summary>
    [MaxLength(CodeLimit)] public string? LocationId { get; init; }
    /// <summary>Gets the publisher's role label, such as <c>Агентство</c>.</summary>
    [MaxLength(LabelLimit)] public string? SellerType { get; init; }
    /// <summary>Gets the publisher's public display name.</summary>
    [MaxLength(LabelLimit)] public string? SellerName { get; init; }
    /// <summary>Gets the publisher's profile URL on the site.</summary>
    [MaxLength(UrlLimit)] public string? SellerUrl { get; init; }
    /// <summary>Gets the publisher's languages label.</summary>
    [MaxLength(LabelLimit)] public string? SellerLanguages { get; init; }
    /// <summary>Gets the publisher's own reference for the ad (the page's "In CRM" ID).</summary>
    [MaxLength(CodeLimit)] public string? AgencyReference { get; init; }
    /// <summary>Gets the paid placement label, such as <c>Premium</c>.</summary>
    [MaxLength(LabelLimit)] public string? PromotionLabel { get; init; }
    /// <summary>Gets the distinct full-size gallery image URLs in page order.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<string> ImageUrls { get; init; }
    /// <summary>Gets parameter tags listed without a value.</summary>
    [MaxLength(FeatureLimit)] public required IReadOnlyList<string> Features { get; init; }
    /// <summary>Gets the location and parameter labels and values that have no typed field.</summary>
    public required IReadOnlyDictionary<string, string> Attributes { get; init; }

    private static readonly JsonSerializerOptions Wire = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record NativeEnvelope(string Schema, string ParserVersion, RealtingSourceFields Fields);

    /// <summary>Gets the envelope schema from the same JSON contract used to serialize captures.</summary>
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
                if (node is JsonObject field && context.PropertyInfo is { AttributeProvider: { } attributes } property
                    && attributes.GetCustomAttributes(typeof(MaxLengthAttribute), true).FirstOrDefault() is MaxLengthAttribute limit)
                    field[LimitKeyword(property.PropertyType)] = limit.Length;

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
        ((JsonObject)fieldProperties["sellerUrl"]!)["format"] = "uri";
        ((JsonObject)fieldProperties["currency"]!)["pattern"] = "^[A-Z]{3}$";
        ((JsonObject)fieldProperties["countryCode"]!)["pattern"] = "^[A-Z]{2}$";
        ((JsonObject)fieldProperties["priceAmount"]!)["exclusiveMinimum"] = 0;
        ((JsonObject)fieldProperties["areaSquareMetres"]!)["exclusiveMinimum"] = 0;
        ((JsonObject)fieldProperties["livingAreaSquareMetres"]!)["exclusiveMinimum"] = 0;
        ((JsonObject)fieldProperties["roomCount"]!)["minimum"] = 0;
        ((JsonObject)fieldProperties["buildingFloors"]!)["minimum"] = 1;
        ((JsonObject)fieldProperties["latitude"]!)["minimum"] = -90;
        ((JsonObject)fieldProperties["latitude"]!)["maximum"] = 90;
        ((JsonObject)fieldProperties["longitude"]!)["minimum"] = -180;
        ((JsonObject)fieldProperties["longitude"]!)["maximum"] = 180;
        var image = (JsonObject)((JsonObject)fieldProperties["imageUrls"]!)["items"]!;
        image["maxLength"] = UrlLimit;
        image["format"] = "uri";
        ((JsonObject)((JsonObject)fieldProperties["features"]!)["items"]!)["maxLength"] = LabelLimit;
        var byCurrency = (JsonObject)fieldProperties["priceByCurrency"]!;
        byCurrency["propertyNames"] = new JsonObject { ["pattern"] = "^[A-Z]{3}$" };
        ((JsonObject)byCurrency["additionalProperties"]!)["maxLength"] = PriceTextLimit;
        var attributes = (JsonObject)fieldProperties["attributes"]!;
        attributes["maxProperties"] = AttributeLimit;
        attributes["propertyNames"] = new JsonObject { ["maxLength"] = AttributeNameLimit };
        ((JsonObject)attributes["additionalProperties"]!)["maxLength"] = AttributeValueLimit;
        return JsonSerializer.SerializeToElement(root);
    }

    private static string LimitKeyword(Type type)
    {
        if (type == typeof(string))
            return "maxLength";

        return type.GetInterfaces().Any(item => item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
            || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)
            ? "maxProperties"
            : typeof(IEnumerable).IsAssignableFrom(type) ? "maxItems" : "maxLength";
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

/// <summary>Represents a dated price in a Realting ad's price history.</summary>
public sealed record RealtingPricePoint
{
    /// <summary>Gets the date of the price, when the label parses as <c>dd.MM.yyyy</c>.</summary>
    public DateOnly? Date { get; init; }
    /// <summary>Gets the date label as shown.</summary>
    [MaxLength(RealtingSourceFields.CodeLimit)] public string? DateText { get; init; }
    /// <summary>Gets the price as shown.</summary>
    [MaxLength(RealtingSourceFields.PriceTextLimit)] public string? PriceText { get; init; }
    /// <summary>Gets the price in US dollars.</summary>
    public decimal? AmountUsd { get; init; }
    /// <summary>Gets the price in each display currency, keyed by ISO code.</summary>
    [MaxLength(RealtingSourceFields.CurrencyLimit)] public required IReadOnlyDictionary<string, string> PriceByCurrency { get; init; }
}

/// <summary>The transactions Realting's Tashkent catalogs publish.</summary>
public enum RealtingDealType
{
    /// <summary>A sale, read from <c>/property/{id}</c>.</summary>
    Sale,
    /// <summary>A long-term rental, read from <c>/property-to-rent/{id}</c>.</summary>
    LongTermRent,
}
