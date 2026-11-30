using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.BirBir;

/// <summary>Maps a BirBir ad's native fields (<c>birbir.ad.v1</c>) to the apartment rental projection; the listing prompt
/// receives none of its attributes and no seller.</summary>
public sealed partial class BirBirSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => BirBirSourceFields.Schema;

    /// <inheritdoc />
    public bool PromptsAttributes => false;

    /// <inheritdoc />
    public string Seller(JsonElement fields) => "";

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var propertyType = input.Native("propertyType");
        var transaction = input.Native("transaction");

        if (propertyType?.Raw != "apartment" || transaction?.Raw != "rent")
            return null;

        input.Record("/property/kind", propertyType, "sourceField");
        input.Record("/offers/0/transaction", transaction, "sourceField");
        var unit = new ListingUnit(
            Rooms: input.Count("/unit/rooms", input.Native("roomCount") ?? input.Attribute("Комнаты", "Xonalar"), 1, 250),
            Floor: input.Count("/unit/floor", input.Native("floor") ?? input.Attribute("Этаж", "Qavat"), -20, 300),
            BuildingFloors: input.Count("/unit/buildingFloors",
                input.Native("buildingFloors") ?? input.Attribute("Этажность здания", "Qavatlar soni"), 1, 300),
            TotalAreaM2: input.Area("/unit/totalAreaM2", input.Native("areaSquareMetres") ?? input.Attribute("Площадь", "Kvadrat")));
        input.CheckMeasurements(unit, ListingPropertyKind.Apartment);

        var currencyField = input.Native("currency");
        var currency = ListingFieldInput.Currency(currencyField?.Raw);

        if (currency is not null) input.Record("/offers/0/price/currency", currencyField, "sourceField");
        else input.Reject("/offers/0/price/currency", currencyField, "unknownCurrency");

        var price = input.Money(input.Native("priceAmount"), currency, input.Native("priceText"));
        var place = input.Place(input.Native("city"), input.Native("district"), input.Native("addressText"), null, null);

        return new()
        {
            Property = new(ListingPropertyKind.Apartment),
            Unit = unit,
            Offers = [new(ListingTransaction.Rent, input.Period(input.Native("pricing", "period") ?? input.Attribute("Период аренды")), price)],
            Place = place,
            Mapping = input.Mapping,
        };
    }
}
