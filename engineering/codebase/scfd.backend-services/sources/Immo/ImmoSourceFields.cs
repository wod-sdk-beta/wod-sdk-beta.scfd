using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Immo;

/// <summary>Represents the native fields of an Immo apartment ad or new-build complex.</summary>
/// <remarks>One envelope serves both kinds; a field the other kind carries is null, and a list it carries is empty.</remarks>
public sealed record ImmoSourceFields
{
    /// <summary>Holds the native schema identifier for Immo ads and complexes.</summary>
    public const string Schema = "immo.ad.v1";
    internal const int IdLimit = 128;
    internal const int UrlLimit = 2048;
    internal const int TitleLimit = 500;
    internal const int DescriptionLimit = 24000;
    internal const int LabelLimit = 256;
    internal const int DateTextLimit = 80;
    internal const int ImageLimit = 30;
    internal const int MetroLimit = 10;
    internal const int LayoutLimit = 20;
    internal const int OfferLimit = 50;
    internal const int PromotionLimit = 10;
    internal const int AttributeLimit = 40;
    internal const int AttributeNameLimit = 100;
    internal const int AttributeValueLimit = 500;

    /// <summary>Gets what the post describes: one apartment ad or one residential complex.</summary>
    public required ImmoType Type { get; init; }
    /// <summary>Gets the numeric ID within its kind, as a string.</summary>
    [MaxLength(IdLimit)] public required string ExternalId { get; init; }
    /// <summary>Gets the site's own address for the post.</summary>
    [MaxLength(UrlLimit)] public required string Url { get; init; }
    /// <summary>Gets the URL slug, without the ID suffix.</summary>
    [MaxLength(LabelLimit)] public string? Slug { get; init; }
    /// <summary>Gets the language the page was rendered in, when known.</summary>
    public ImmoLocaleType? LocaleType { get; init; }
    /// <summary>Gets the title in the page language (<c>name</c>).</summary>
    [MaxLength(TitleLimit)] public required string Title { get; init; }
    /// <summary>Gets the Uzbek title (<c>name_uz</c>).</summary>
    [MaxLength(TitleLimit)] public string? TitleUz { get; init; }
    /// <summary>Gets the description as plain text in the page language.</summary>
    [MaxLength(DescriptionLimit)] public string? Description { get; init; }
    /// <summary>Gets the Uzbek description as plain text.</summary>
    [MaxLength(DescriptionLimit)] public string? DescriptionUz { get; init; }

    /// <summary>Gets an apartment's price; a published zero is a placeholder and stays null.</summary>
    public decimal? PriceAmount { get; init; }
    /// <summary>Gets an apartment's price per square metre; a published zero stays null.</summary>
    public decimal? PricePerSquareMetre { get; init; }
    /// <summary>Gets a complex's lowest price; a published zero stays null.</summary>
    public decimal? MinPrice { get; init; }
    /// <summary>Gets a complex's highest price; a published zero stays null.</summary>
    public decimal? MaxPrice { get; init; }
    /// <summary>Gets a complex's lowest price per square metre; a published zero stays null.</summary>
    public decimal? MinPricePerSquareMetre { get; init; }
    /// <summary>Gets a complex's highest price per square metre; a published zero stays null.</summary>
    public decimal? MaxPricePerSquareMetre { get; init; }
    /// <summary>Gets the currency label as published, such as <c>y.e.</c>.</summary>
    [MaxLength(LabelLimit)] public string? CurrencyLabel { get; init; }
    /// <summary>Gets the currency the label stands for; <c>y.e.</c> is read as US dollars.</summary>
    public ImmoCurrencyType? CurrencyType { get; init; }
    /// <summary>Gets whether an apartment's price is a "from" price.</summary>
    public bool? IsPriceFrom { get; init; }
    /// <summary>Gets whether the source flags an apartment as available on mortgage.</summary>
    public bool? HasMortgage { get; init; }
    /// <summary>Gets the source's availability key, such as <c>in_stock</c>.</summary>
    [MaxLength(LabelLimit)] public string? Availability { get; init; }

    /// <summary>Gets an apartment's total area in square metres, read from its title.</summary>
    public decimal? AreaSquareMetres { get; init; }
    /// <summary>Gets an apartment's room count, read from its title.</summary>
    public int? RoomCount { get; init; }
    /// <summary>Gets an apartment's floor, read from its title.</summary>
    public int? Floor { get; init; }
    /// <summary>Gets the number of floors in an apartment's building, read from its title.</summary>
    public int? BuildingFloors { get; init; }
    /// <summary>Gets the displayed "updated" label, such as <c>вчера</c>; it is left out of the content projection.</summary>
    [MaxLength(DateTextLimit)] public string? UpdatedText { get; init; }

    /// <summary>Gets the ID of the complex an apartment belongs to.</summary>
    [MaxLength(IdLimit)] public string? ComplexId { get; init; }
    /// <summary>Gets the slug of the complex an apartment belongs to.</summary>
    [MaxLength(LabelLimit)] public string? ComplexSlug { get; init; }
    /// <summary>Gets the name of the complex an apartment belongs to.</summary>
    [MaxLength(TitleLimit)] public string? ComplexName { get; init; }
    /// <summary>Gets the page of the complex an apartment belongs to.</summary>
    [MaxLength(UrlLimit)] public string? ComplexUrl { get; init; }
    /// <summary>Gets the handover label, such as <c>Сдан, 2021 г.</c> or <c>Строится до 3 кв. 2027 г.</c>.</summary>
    [MaxLength(LabelLimit)] public string? HandoverText { get; init; }
    /// <summary>Gets a complex's planned or actual handover date.</summary>
    public DateOnly? HandoverDate { get; init; }
    /// <summary>Gets a complex's class label, such as <c>Бизнес</c>.</summary>
    [MaxLength(LabelLimit)] public string? ClassName { get; init; }

    /// <summary>Gets the publishing organization's ID (an apartment's realtor, a complex's developer).</summary>
    [MaxLength(IdLimit)] public string? SellerId { get; init; }
    /// <summary>Gets the publishing organization's slug.</summary>
    [MaxLength(LabelLimit)] public string? SellerSlug { get; init; }
    /// <summary>Gets the publishing organization's type key, such as <c>realtor</c> or <c>builder</c>.</summary>
    [MaxLength(LabelLimit)] public string? SellerType { get; init; }
    /// <summary>Gets the type label in the page language, such as <c>Риэлтор</c>.</summary>
    [MaxLength(LabelLimit)] public string? SellerTypeLabel { get; init; }
    /// <summary>Gets the publishing organization's logo.</summary>
    [MaxLength(UrlLimit)] public string? SellerLogoUrl { get; init; }
    /// <summary>Gets a complex's developer company name; an apartment's seller name stays out of the envelope.</summary>
    [MaxLength(LabelLimit)] public string? DeveloperName { get; init; }
    /// <summary>Gets the developer's finished project count.</summary>
    public int? DeveloperFinishedProjects { get; init; }
    /// <summary>Gets the developer's project count still in progress.</summary>
    public int? DeveloperInProgressProjects { get; init; }
    /// <summary>Gets whether the publisher lists a phone number; the number itself stays out of the envelope.</summary>
    public bool HasPhone { get; init; }

    /// <summary>Gets the region route key, such as <c>tashkent</c>.</summary>
    [MaxLength(LabelLimit)] public string? RegionSlug { get; init; }
    /// <summary>Gets the region label, such as <c>г. Ташкент</c>.</summary>
    [MaxLength(LabelLimit)] public string? City { get; init; }
    /// <summary>Gets the district label in the page language.</summary>
    [MaxLength(LabelLimit)] public string? District { get; init; }
    /// <summary>Gets the Uzbek district label.</summary>
    [MaxLength(LabelLimit)] public string? DistrictUz { get; init; }
    /// <summary>Gets the street address in the page language.</summary>
    [MaxLength(LabelLimit)] public string? Address { get; init; }
    /// <summary>Gets the Uzbek street address.</summary>
    [MaxLength(LabelLimit)] public string? AddressUz { get; init; }
    /// <summary>Gets the landmark in the page language.</summary>
    [MaxLength(LabelLimit)] public string? Landmark { get; init; }
    /// <summary>Gets the published latitude.</summary>
    public decimal? Latitude { get; init; }
    /// <summary>Gets the published longitude.</summary>
    public decimal? Longitude { get; init; }
    /// <summary>Gets the static map image of the location.</summary>
    [MaxLength(UrlLimit)] public string? MapImageUrl { get; init; }
    /// <summary>Gets the nearby metro stations and their distances.</summary>
    [MaxLength(MetroLimit)] public required IReadOnlyList<ImmoMetro> Metros { get; init; }

    /// <summary>Gets a complex's room-type layouts with their price ranges and smallest areas.</summary>
    [MaxLength(LayoutLimit)] public required IReadOnlyList<ImmoLayout> Layouts { get; init; }
    /// <summary>Gets the apartment offers a complex page lists itself.</summary>
    [MaxLength(OfferLimit)] public required IReadOnlyList<ImmoOffer> Offers { get; init; }
    /// <summary>Gets how many offers the complex reports, which can exceed the listed ones.</summary>
    public int? OfferCount { get; init; }
    /// <summary>Gets a complex's payment promotions, such as mortgage or installment terms.</summary>
    [MaxLength(PromotionLimit)] public required IReadOnlyList<ImmoPromotion> Promotions { get; init; }
    /// <summary>Gets a complex's wall material (attribute <c>wall</c>).</summary>
    [MaxLength(LabelLimit)] public string? WallMaterial { get; init; }
    /// <summary>Gets a complex's finishing (attribute <c>finishing</c>).</summary>
    [MaxLength(LabelLimit)] public string? Finishing { get; init; }
    /// <summary>Gets a complex's ceiling height label (attribute <c>ceiling-height</c>).</summary>
    [MaxLength(LabelLimit)] public string? CeilingHeightText { get; init; }
    /// <summary>Gets a complex's floor-count label (attribute <c>floors</c>).</summary>
    [MaxLength(LabelLimit)] public string? FloorsText { get; init; }
    /// <summary>Gets a complex's site area label (attribute <c>area</c>).</summary>
    [MaxLength(LabelLimit)] public string? SiteAreaText { get; init; }
    /// <summary>Gets a complex's building count (attribute <c>number-of-housings</c>).</summary>
    public int? HousingCount { get; init; }
    /// <summary>Gets whether a complex has underground parking (attribute <c>underground-parking</c>).</summary>
    public bool? HasUndergroundParking { get; init; }
    /// <summary>Gets whether a complex has security (attribute <c>security</c>).</summary>
    public bool? HasSecurity { get; init; }
    /// <summary>Gets whether a complex has commercial premises (attribute <c>commercial-room</c>).</summary>
    public bool? HasCommercialRoom { get; init; }

    /// <summary>Gets the JSON-LD <c>AggregateOffer.lowPrice</c>; a published zero stays null.</summary>
    public decimal? JsonLdLowPrice { get; init; }
    /// <summary>Gets the JSON-LD <c>AggregateOffer.highPrice</c>; a published zero stays null.</summary>
    public decimal? JsonLdHighPrice { get; init; }
    /// <summary>Gets the JSON-LD <c>AggregateOffer.offerCount</c>.</summary>
    public int? JsonLdOfferCount { get; init; }
    /// <summary>Gets the JSON-LD <c>priceCurrency</c> as published; it reads <c>UZS</c> while the amounts are in y.e.</summary>
    [MaxLength(LabelLimit)] public string? JsonLdPriceCurrency { get; init; }
    /// <summary>Gets the JSON-LD <c>priceValidUntil</c>.</summary>
    public DateTimeOffset? JsonLdPriceValidUntil { get; init; }

    /// <summary>Gets the distinct original photo URLs, the main photo first.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<string> ImageUrls { get; init; }
    /// <summary>Gets every published attribute by its label, plus any scalar property this version does not type.</summary>
    public required IReadOnlyDictionary<string, string> Attributes { get; init; }

    private static readonly JsonSerializerOptions Wire = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record NativeEnvelope(string Schema, string ParserVersion, ImmoSourceFields Fields);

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
        foreach (var price in new[] { "priceAmount", "pricePerSquareMetre", "minPrice", "maxPrice", "minPricePerSquareMetre",
                     "maxPricePerSquareMetre", "jsonLdLowPrice", "jsonLdHighPrice", "areaSquareMetres" })
            ((JsonObject)fieldProperties[price]!)["exclusiveMinimum"] = 0;
        ((JsonObject)fieldProperties["roomCount"]!)["minimum"] = 0;
        ((JsonObject)fieldProperties["buildingFloors"]!)["minimum"] = 1;
        var image = (JsonObject)((JsonObject)fieldProperties["imageUrls"]!)["items"]!;
        image["maxLength"] = UrlLimit;
        image["format"] = "uri";

        var attributes = (JsonObject)fieldProperties["attributes"]!;
        attributes["maxProperties"] = AttributeLimit;
        attributes["propertyNames"] = new JsonObject { ["maxLength"] = AttributeNameLimit };
        ((JsonObject)attributes["additionalProperties"]!)["maxLength"] = AttributeValueLimit;
        return JsonSerializer.SerializeToElement(root);
    }

    internal static string? ReadText(string? value, int limit)
    {
        var text = value?.Replace("\0", "�", StringComparison.Ordinal).Replace('\u00A0', ' ').Trim();

        if (string.IsNullOrEmpty(text))
            return null;
        if (text.Length <= limit)
            return text;

        return text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }
}

/// <summary>Represents a metro station listed near an Immo property.</summary>
public sealed record ImmoMetro
{
    /// <summary>Gets the station ID.</summary>
    [MaxLength(ImmoSourceFields.IdLimit)] public string? Id { get; init; }
    /// <summary>Gets the station slug.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public required string Slug { get; init; }
    /// <summary>Gets the station name in the page language.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? Name { get; init; }
    /// <summary>Gets the published distance in metres.</summary>
    public int? DistanceMetres { get; init; }
    /// <summary>Gets the metro line number.</summary>
    public int? LineNumber { get; init; }
    /// <summary>Gets the metro line name in the page language.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? LineName { get; init; }
}

/// <summary>Represents a room-type layout group in an Immo complex.</summary>
public sealed record ImmoLayout
{
    /// <summary>Gets the group label, such as <c>1 комнатные</c>.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public required string Name { get; init; }
    /// <summary>Gets the room count the group stands for.</summary>
    public int? RoomCount { get; init; }
    /// <summary>Gets the offer count label, such as <c>1 предложение</c>.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? OfferCountText { get; init; }
    /// <summary>Gets the price range label as published.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? PriceRangeText { get; init; }
    /// <summary>Gets the lowest price read from the range label; a zero stays null.</summary>
    public decimal? LowPrice { get; init; }
    /// <summary>Gets the highest price read from the range label; a zero stays null.</summary>
    public decimal? HighPrice { get; init; }
    /// <summary>Gets the smallest area in the group in square metres.</summary>
    public decimal? MinAreaSquareMetres { get; init; }
}

/// <summary>Represents an apartment offer in an Immo complex.</summary>
public sealed record ImmoOffer
{
    /// <summary>Gets the offer's apartment ID.</summary>
    [MaxLength(ImmoSourceFields.IdLimit)] public required string Id { get; init; }
    /// <summary>Gets the offer title, such as <c>36 м², 1-комн. квартира, 2-16/16</c>.</summary>
    [MaxLength(ImmoSourceFields.TitleLimit)] public string? Title { get; init; }
    /// <summary>Gets the price; a published zero stays null.</summary>
    public decimal? PriceAmount { get; init; }
    /// <summary>Gets the price per square metre; a published zero stays null.</summary>
    public decimal? PricePerSquareMetre { get; init; }
    /// <summary>Gets whether the price is a "from" price.</summary>
    public bool? IsPriceFrom { get; init; }
    /// <summary>Gets whether the source flags the offer as available on mortgage.</summary>
    public bool? HasMortgage { get; init; }
    /// <summary>Gets the area in square metres.</summary>
    public decimal? AreaSquareMetres { get; init; }
    /// <summary>Gets the room label, such as <c>1 комната</c>.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? RoomsText { get; init; }
    /// <summary>Gets the floor or floor range label, such as <c>2-16</c>.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? FloorText { get; init; }
    /// <summary>Gets the number of floors in the building.</summary>
    public int? BuildingFloors { get; init; }
    /// <summary>Gets the handover label.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? HandoverText { get; init; }
    /// <summary>Gets the finishing label.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? Finishing { get; init; }
}

/// <summary>Represents a payment promotion for an Immo complex.</summary>
public sealed record ImmoPromotion
{
    /// <summary>Gets the promotion type key, such as <c>mortgage</c> or <c>installment</c>.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? Type { get; init; }
    /// <summary>Gets the promotion name.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public required string Name { get; init; }
    /// <summary>Gets the short announcement.</summary>
    [MaxLength(ImmoSourceFields.LabelLimit)] public string? Announcement { get; init; }
    /// <summary>Gets the longer description.</summary>
    [MaxLength(ImmoSourceFields.AttributeValueLimit)] public string? Description { get; init; }
    /// <summary>Gets the end date label, when the promotion has one.</summary>
    [MaxLength(ImmoSourceFields.DateTextLimit)] public string? ActiveUntil { get; init; }
}

/// <summary>The kinds of post the reader keeps.</summary>
public enum ImmoType
{
    /// <summary>One apartment for sale, read from the apartment catalog.</summary>
    Apartment,
    /// <summary>One residential complex, read from its page.</summary>
    Complex,
}

/// <summary>The page languages Immo renders.</summary>
public enum ImmoLocaleType
{
    /// <summary>Russian, the default.</summary>
    Ru,
    /// <summary>Uzbek (Latin).</summary>
    Uz,
}

/// <summary>The currencies Immo prices in.</summary>
public enum ImmoCurrencyType
{
    /// <summary>US dollar, which the site labels <c>y.e.</c> (conventional units).</summary>
    [JsonStringEnumMemberName("USD")]
    Usd,
}
