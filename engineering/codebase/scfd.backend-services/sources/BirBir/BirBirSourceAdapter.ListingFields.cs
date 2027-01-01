using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;

/// <summary>Maps a BirBir ad's <c>birbir.ad.v1</c> fields to the rental projection; no attributes or seller.</summary>
public sealed partial class BirBirSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => BirBirSourceFields.Schema;

    /// <inheritdoc />
    public bool ShouldPromptAttributes => false;

    /// <inheritdoc />
    public string Seller(JsonElement fields)
    {
        return "";
    }

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var propertyType = input.Native("propertyType");
        var transaction = input.Native("transactionType");

        if (propertyType?.Raw != "apartment" || transaction?.Raw != "rent")
            return null;

        input.Record("/property/type", propertyType, "sourceField");
        input.Record("/offers/0/transactionType", transaction, "sourceField");
        var unit = new ListingUnit(
            Rooms: input.Count("/unit/rooms", input.Native("roomCount") ?? input.Attribute("Комнаты", "Xonalar"), 1, 250),
            Floor: input.Count("/unit/floor", input.Native("floor") ?? input.Attribute("Этаж", "Qavat"), -20, 300),
            BuildingFloors: input.Count("/unit/buildingFloors",
                input.Native("buildingFloors") ?? input.Attribute("Этажность здания", "Qavatlar soni"), 1, 300),
            TotalAreaM2: input.Area("/unit/totalAreaM2", input.Native("areaSquareMetres") ?? input.Attribute("Площадь", "Kvadrat")));
        input.CheckMeasurements(unit, ListingPropertyType.Apartment);

        var currencyField = input.Native("currencyType");
        var currency = ListingFieldInput.Currency(currencyField?.Raw);

        if (currency is not null) input.Record("/offers/0/price/currency", currencyField, "sourceField");
        else input.Reject("/offers/0/price/currency", currencyField, "unknownCurrency");

        var price = input.Money(input.Native("priceAmount"), currency, input.Native("priceText"));
        var place = input.Place(input.Native("city"), input.Native("district"), input.Native("addressText"), null, null);

        return new()
        {
            Property = new(ListingPropertyType.Apartment),
            Unit = unit,
            Offers = [new(ListingTransactionType.Rent, input.Period(input.Native("pricing", "period") ?? input.Attribute("Период аренды")), price)],
            Place = place,
            Mapping = input.Mapping,
        };
    }
}
