using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Etagi;

/// <summary>The versioned fields of an Etagi Tashkent apartment ad, read from the page's embedded <c>var data</c>
/// state and its server-rendered blocks.</summary>
public sealed record EtagiSourceFields
{
    /// <summary>The native schema identifier read by SCFD consumers.</summary>
    public const string Schema = "etagi.ad.v1";
    internal const int IdLimit = 128;
    internal const int UrlLimit = 2048;
    internal const int TitleLimit = 500;
    internal const int DescriptionLimit = 24000;
    internal const int LabelLimit = 256;
    internal const int PriceTextLimit = 128;
    internal const int DateTextLimit = 80;
    internal const int ImageLimit = 30;
    internal const int MetroLimit = 10;
    internal const int BreadcrumbLimit = 10;
    internal const int AttributeLimit = 40;
    internal const int AttributeNameLimit = 100;
    internal const int AttributeValueLimit = 500;

    /// <summary>Gets the numeric object ID (<c>object_id</c>, the ID in the ad URL) as a string.</summary>
    [MaxLength(IdLimit)] public required string ExternalId { get; init; }
    /// <summary>Gets the canonical ad URL.</summary>
    [MaxLength(UrlLimit)] public required string Url { get; init; }
    /// <summary>Gets the language the page was rendered in, when known.</summary>
    public EtagiLocale? Locale { get; init; }
    /// <summary>Gets the ad title shown on the page, else the page's <c>title</c>.</summary>
    [MaxLength(TitleLimit)] public required string Title { get; init; }
    /// <summary>Gets the page's <c>title</c> element.</summary>
    [MaxLength(TitleLimit)] public string? PageTitle { get; init; }
    /// <summary>Gets the description (<c>notes</c>), with phone numbers replaced by <c>[phone]</c>.</summary>
    [MaxLength(DescriptionLimit)] public string? Description { get; init; }
    /// <summary>Gets the ad's status, such as <c>active</c>.</summary>
    [MaxLength(LabelLimit)] public string? Status { get; init; }
    /// <summary>Gets the deal type (<c>action_sl</c>).</summary>
    public required EtagiTransaction Transaction { get; init; }
    /// <summary>Gets the realty class (<c>class</c>); the reader keeps <c>flats</c> only.</summary>
    [MaxLength(LabelLimit)] public required string RealtyClass { get; init; }
    /// <summary>Gets the object type key (<c>type</c>), such as <c>flat</c>.</summary>
    [MaxLength(LabelLimit)] public string? ObjectType { get; init; }
    /// <summary>Gets the object type label (<c>type_text</c>).</summary>
    [MaxLength(LabelLimit)] public string? ObjectTypeText { get; init; }
    /// <summary>Gets the object type code (<c>object_type_id</c>).</summary>
    public int? ObjectTypeId { get; init; }
    /// <summary>Gets the ticket type code (<c>ticket_type_id</c>); 1 on the probed sale ad, 3 on the rent ad.</summary>
    public int? TicketTypeId { get; init; }
    /// <summary>Gets the agency's property record ID (<c>_object_id</c>), which differs from the ad's object ID.</summary>
    [MaxLength(IdLimit)] public string? PropertyId { get; init; }
    /// <summary>Gets the price (<c>price</c>) in <see cref="PriceCurrency"/>; per month on a rent ad.</summary>
    public decimal? PriceAmount { get; init; }
    /// <summary>Gets the currency the page shows prices in (<c>ui.activeCurrency.selected</c>).</summary>
    public EtagiCurrency? PriceCurrency { get; init; }
    /// <summary>Gets the price per square metre (<c>price_m2</c>).</summary>
    public decimal? PricePerSquareMetre { get; init; }
    /// <summary>Gets the displayed price, such as <c>269 000 у.е.</c>.</summary>
    [MaxLength(PriceTextLimit)] public string? PriceText { get; init; }
    /// <summary>Gets the displayed price period, such as <c>мес.</c> on a rent ad.</summary>
    [MaxLength(LabelLimit)] public string? PricePeriodText { get; init; }
    /// <summary>Gets the rent deposit (<c>deposit</c>) in <see cref="PriceCurrency"/>.</summary>
    public decimal? Deposit { get; init; }
    /// <summary>Gets the area in square metres (<c>square</c>).</summary>
    public decimal? AreaSquareMetres { get; init; }
    /// <summary>Gets the total area in square metres (<c>square_total</c>).</summary>
    public decimal? TotalAreaSquareMetres { get; init; }
    /// <summary>Gets the kitchen area in square metres (<c>square_kitchen</c>).</summary>
    public decimal? KitchenAreaSquareMetres { get; init; }
    /// <summary>Gets the ceiling height in metres (<c>additional_meta.ceiling_height</c>).</summary>
    public decimal? CeilingHeightMetres { get; init; }
    /// <summary>Gets the room count (<c>rooms</c>).</summary>
    public int? RoomCount { get; init; }
    /// <summary>Gets the apartment's floor (<c>floor</c>).</summary>
    public int? Floor { get; init; }
    /// <summary>Gets the number of floors in the building (<c>floors</c>).</summary>
    public int? BuildingFloors { get; init; }
    /// <summary>Gets the year the building was built (<c>building_year</c>).</summary>
    public int? BuildingYear { get; init; }
    /// <summary>Gets the handover year of a building under construction (<c>deadline_y</c>).</summary>
    public int? DeadlineYear { get; init; }
    /// <summary>Gets the source's <c>ondeadline</c> flag.</summary>
    public bool? OnDeadline { get; init; }
    /// <summary>Gets the repair type code (<c>keep</c>).</summary>
    [MaxLength(LabelLimit)] public string? RepairTypeId { get; init; }
    /// <summary>Gets the repair label from the characteristics block, such as <c>Евроремонт</c>.</summary>
    [MaxLength(LabelLimit)] public string? RepairText { get; init; }
    /// <summary>Gets the wall material code (<c>wall_id</c>).</summary>
    [MaxLength(IdLimit)] public string? WallId { get; init; }
    /// <summary>Gets the wall material label (<c>meta.walls</c>).</summary>
    [MaxLength(LabelLimit)] public string? WallsText { get; init; }
    /// <summary>Gets whether the apartment is a studio (<c>studio</c>).</summary>
    public bool? IsStudio { get; init; }
    /// <summary>Gets the studio type code (<c>studio_type</c>).</summary>
    public int? StudioTypeId { get; init; }
    /// <summary>Gets whether the ad is a new build (<c>isNewBuilding</c>).</summary>
    public bool? IsNewBuilding { get; init; }
    /// <summary>Gets the source's <c>euro</c> flag, whose meaning the page does not label.</summary>
    public bool? Euro { get; init; }
    /// <summary>Gets whether the agency sells exclusively (<c>is_exclusive</c>).</summary>
    public bool? IsExclusive { get; init; }
    /// <summary>Gets the source's <c>is_sell_off</c> flag.</summary>
    public bool? IsSellOff { get; init; }
    /// <summary>Gets whether a debt transfers with the sale (<c>debt_transfer</c>).</summary>
    public bool? DebtTransfer { get; init; }
    /// <summary>Gets whether a share rather than the whole apartment is sold (<c>share_sale</c>).</summary>
    public bool? ShareSale { get; init; }
    /// <summary>Gets whether instalments are offered (<c>hasInstallment</c>).</summary>
    public bool? HasInstallment { get; init; }
    /// <summary>Gets the source's <c>with_stuff</c> flag on a sale ad.</summary>
    public bool? WithStuff { get; init; }
    /// <summary>Gets whether an online showing is offered (<c>online_showing</c>).</summary>
    public bool? OnlineShowing { get; init; }
    /// <summary>Gets the rental period code (<c>rental_period</c>); its label is in <see cref="Attributes"/>.</summary>
    public int? RentalPeriodId { get; init; }
    /// <summary>Gets the source's <c>short_period</c> flag on a rent ad.</summary>
    public bool? ShortPeriod { get; init; }
    /// <summary>Gets the number of beds (<c>beds_count</c>).</summary>
    public int? BedsCount { get; init; }
    /// <summary>Gets whether pets are allowed (<c>animals_allowed</c>).</summary>
    public bool? AnimalsAllowed { get; init; }
    /// <summary>Gets whether children are allowed (<c>children_allowed</c>).</summary>
    public bool? ChildrenAllowed { get; init; }
    /// <summary>Gets whether students are accepted (<c>for_students</c>).</summary>
    public bool? ForStudents { get; init; }
    /// <summary>Gets the source's <c>without_furniture</c> flag.</summary>
    public bool? WithoutFurniture { get; init; }
    /// <summary>Gets the source's <c>komunal_cost</c> flag; the page's utilities wording is in <see cref="Attributes"/>.</summary>
    public bool? UtilitiesCost { get; init; }
    /// <summary>Gets the source's <c>komunal_counts</c> (metered utilities) flag.</summary>
    public bool? UtilitiesMeters { get; init; }
    /// <summary>Gets the source's <c>komunal_heating</c> flag.</summary>
    public bool? UtilitiesHeating { get; init; }
    /// <summary>Gets the city (<c>meta.city</c>).</summary>
    [MaxLength(LabelLimit)] public string? City { get; init; }
    /// <summary>Gets the city district with its micro-district (<c>meta.city_district</c>).</summary>
    [MaxLength(LabelLimit)] public string? CityDistrict { get; init; }
    /// <summary>Gets the district name (<c>meta.district</c>).</summary>
    [MaxLength(LabelLimit)] public string? District { get; init; }
    /// <summary>Gets the street (<c>meta.street</c>).</summary>
    [MaxLength(LabelLimit)] public string? Street { get; init; }
    /// <summary>Gets the house number (<c>house_num</c>, else <c>house_address_number</c>).</summary>
    [MaxLength(LabelLimit)] public string? House { get; init; }
    /// <summary>Gets the residential complex name (<c>meta.newcomplex</c>).</summary>
    [MaxLength(LabelLimit)] public string? NewComplex { get; init; }
    /// <summary>Gets the address line the page shows.</summary>
    [MaxLength(LabelLimit)] public string? AddressText { get; init; }
    /// <summary>Gets the latitude (<c>la</c>).</summary>
    public decimal? Latitude { get; init; }
    /// <summary>Gets the longitude (<c>lo</c>).</summary>
    public decimal? Longitude { get; init; }
    /// <summary>Gets the city ID (<c>city_id</c>); Tashkent is 1706.</summary>
    [MaxLength(IdLimit)] public string? CityId { get; init; }
    /// <summary>Gets the city district ID (<c>city_district_id</c>).</summary>
    [MaxLength(IdLimit)] public string? CityDistrictId { get; init; }
    /// <summary>Gets the district ID (<c>district_id</c>).</summary>
    [MaxLength(IdLimit)] public string? DistrictId { get; init; }
    /// <summary>Gets the street ID (<c>street_id</c>).</summary>
    [MaxLength(IdLimit)] public string? StreetId { get; init; }
    /// <summary>Gets the address (building) ID (<c>address_id</c>).</summary>
    [MaxLength(IdLimit)] public string? AddressId { get; init; }
    /// <summary>Gets the residential complex ID (<c>newhouses_id</c>).</summary>
    [MaxLength(IdLimit)] public string? NewHousesId { get; init; }
    /// <summary>Gets the nearby metro stations and their distances (<c>metro_stations</c>).</summary>
    [MaxLength(MetroLimit)] public required IReadOnlyList<EtagiMetro> Metros { get; init; }
    /// <summary>Gets the walk to the nearest metro in minutes (<c>time_to_metro</c>).</summary>
    public int? TimeToMetroMinutes { get; init; }
    /// <summary>Gets the distance to the nearest metro in metres (<c>metro_distance</c>).</summary>
    public int? MetroDistanceMetres { get; init; }
    /// <summary>Gets the agent's account ID (<c>user_id</c>); the agent's name and photo stay out of the envelope.</summary>
    [MaxLength(IdLimit)] public string? AgentId { get; init; }
    /// <summary>Gets the agency office ID (<c>office_id</c>).</summary>
    [MaxLength(IdLimit)] public string? OfficeId { get; init; }
    /// <summary>Gets whether the ad publishes a phone number; the number itself stays out of the envelope.</summary>
    public bool HasPhone { get; init; }
    /// <summary>Gets the photo count the source reports (<c>media.photos</c>).</summary>
    public int? PhotoCount { get; init; }
    /// <summary>Gets whether the ad has videos (<c>has_videos</c>).</summary>
    public bool? HasVideos { get; init; }
    /// <summary>Gets the displayed "ad changed" date, such as <c>27.11.26</c>.</summary>
    [MaxLength(DateTextLimit)] public string? UpdatedAtText { get; init; }
    /// <summary>Gets the instant the ad last changed (<c>ad_updated_at</c>).</summary>
    public DateTimeOffset? UpdatedAtUtc { get; init; }
    /// <summary>Gets the breadcrumb titles (<c>afterSsrData.serverBreadCrumbs</c>).</summary>
    [MaxLength(BreadcrumbLimit)] public required IReadOnlyList<string> Breadcrumbs { get; init; }
    /// <summary>Gets the distinct photo URLs.</summary>
    [MaxLength(ImageLimit)] public required IReadOnlyList<string> ImageUrls { get; init; }
    /// <summary>Gets every shown characteristic and rental term by its label, each non-null <c>additional_meta</c>
    /// value as <c>meta.{name}</c>, and any ad property this version does not type as <c>property.{name}</c>.</summary>
    public required IReadOnlyDictionary<string, string> Attributes { get; init; }

    private static readonly JsonSerializerOptions Wire = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record NativeEnvelope(string Schema, string ParserVersion, EtagiSourceFields Fields);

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
        var image = (JsonObject)((JsonObject)fieldProperties["imageUrls"]!)["items"]!;
        image["maxLength"] = UrlLimit;
        image["format"] = "uri";
        ((JsonObject)((JsonObject)fieldProperties["breadcrumbs"]!)["items"]!)["maxLength"] = LabelLimit;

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

/// <summary>A metro station the ad names near the property.</summary>
public sealed record EtagiMetro
{
    /// <summary>Gets the station ID.</summary>
    [MaxLength(EtagiSourceFields.IdLimit)] public string? Id { get; init; }
    /// <summary>Gets the station name (<c>stationName</c>, else <c>name</c>).</summary>
    [MaxLength(EtagiSourceFields.LabelLimit)] public required string Name { get; init; }
    /// <summary>Gets the published distance in metres.</summary>
    public int? DistanceMetres { get; init; }
}

/// <summary>The page languages Etagi Tashkent renders.</summary>
public enum EtagiLocale
{
    /// <summary>Russian, the default.</summary>
    Ru,
    /// <summary>English (<c>/en-us/</c>).</summary>
    En,
    /// <summary>Uzbek (<c>/uz-uz/</c>).</summary>
    Uz,
}

/// <summary>The deal types the reader keeps, named as the source names them in <c>action_sl</c>.</summary>
public enum EtagiTransaction
{
    /// <summary>Sale (<c>sale</c>, the <c>/realty/</c> catalog).</summary>
    Sale,
    /// <summary>Long-term rent (<c>lease</c>, the <c>/realty_rent/</c> catalog).</summary>
    Lease,
}

/// <summary>The currencies Etagi Tashkent shows prices in (<c>lists.currencies</c>).</summary>
public enum EtagiCurrency
{
    /// <summary>Conventional units (у.е.), the base currency; the site's UZS rate for it is the dollar rate.</summary>
    [JsonStringEnumMemberName("UE")]
    Ue,
    /// <summary>Russian rouble.</summary>
    [JsonStringEnumMemberName("RUB")]
    Rub,
    /// <summary>Uzbekistani som.</summary>
    [JsonStringEnumMemberName("UZS")]
    Uzs,
}
