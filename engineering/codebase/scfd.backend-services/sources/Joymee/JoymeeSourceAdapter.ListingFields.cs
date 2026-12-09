using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;

/// <summary>Maps a Joymee ad's native fields (<c>joymee.ad.v1</c>) for listing work: the apartment projection from the API's
/// provider codes, the attribute lines and the advertiser type.</summary>
public sealed partial class JoymeeSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => JoymeeSourceFields.Schema;

    /// <inheritdoc />
    public bool ShouldPromptAttributes => true;

    /// <inheritdoc />
    /// <remarks>Reads <c>owner</c> for <c>advertiserType</c> 1, <c>agent</c> for 2, else <c>unknown</c>; a badge among the
    /// attributes is never read.</remarks>
    public string Seller(JsonElement fields) =>
        fields.TryGetProperty("advertiserType", out var type) ? AccountType(type) : "unknown";

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var rawKind = input.Native("propertyType") ?? input.Attribute("Тип объекта");

        if (rawKind is { Raw: not ("1" or "Квартира") }) return null;

        var kind = rawKind is null ? (ListingPropertyType?)null : ListingPropertyType.Apartment;
        input.Record("/property/type", rawKind, "sourceField");
        var rawDeal = input.Native("dealType") ?? input.Attribute("Тип сделки");
        var rent = rawDeal is { Raw: "2" or "Долгосрочная аренда" } ? (ListingTransactionType?)ListingTransactionType.Rent : null;
        if (rent is not null) input.Record("/offers/0/transactionType", rawDeal, "sourceField");
        else input.Reject("/offers/0/transactionType", rawDeal, "providerCode");

        input.Reject("/property/renovationType", input.Native("detail", "repair"), "providerCode");
        input.Reject("/property", input.Native("detail", "apartment_type"), "providerCode");
        input.Reject("/publisher/accountClassType", input.Native("advertiserType"), "providerCode");
        var unit = new ListingUnit(
            Rooms: input.Count("/unit/rooms", input.Native("detail", "room_quantity") ?? input.Attribute("Количество комнат"), 0, 250),
            Floor: input.Count("/unit/floor", input.Native("detail", "floor_number") ?? input.Attribute("Этаж"), -20, 300),
            BuildingFloors: input.Count("/unit/buildingFloors", input.Native("detail", "floors_count") ?? input.Attribute("Этажность дома"), 1, 300),
            TotalAreaM2: input.Area("/unit/totalAreaM2", input.Native("detail", "area_m2") ?? input.Attribute("Общая площадь, м²")));
        input.CheckMeasurements(unit, kind);
        var currencyCode = input.Native("pricing", "currency");
        var currency = currencyCode?.Raw switch { "1" => "UZS", "2" => "USD", _ => null };
        if (currency is null) input.Reject("/offers/0/price/currency", currencyCode, "providerCode");
        else input.Record("/offers/0/price/currency", currencyCode, "providerCode");
        var amount = input.Native("pricing", "price");
        var current = input.Money(amount, currency, input.Native("priceText"),
            input.Native("pricing", "price_from"), input.Native("pricing", "price_to"));
        var previous = input.Native("previousPrice");
        var previousAmount = input.Price("/offers/0/previousPrice/amount", previous);
        var prior = previousAmount is null ? null : new ListingMoney(previousAmount, null, previous?.Raw);
        var verified = input.Bool("/publisher/isVerified", input.Native("publisherVerified"));
        return new()
        {
            Property = new(kind), Unit = unit,
            Offers = rent is not null || current is not null || prior is not null
                ? [new ListingOffer(rent, input.Period(input.Native("pricing", "period") ?? input.Attribute("Период аренды")), current, prior)] : [],
            Place = input.Place(input.Native("city"), input.Native("district"), input.Native("addressLine"),
                input.Native("location", "latitude"), input.Native("location", "longitude")),
            Publisher = verified is null ? null : new(null, verified),
            Mapping = input.Mapping,
        };
    }

    private static string AccountType(JsonElement type) => (type.ValueKind == JsonValueKind.String ? type.GetString()?.Trim() : type.ToString()) switch
    {
        "1" => "owner",
        "2" => "agent",
        _ => "unknown",
    };
}
