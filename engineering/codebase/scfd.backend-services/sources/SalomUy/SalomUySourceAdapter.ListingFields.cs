using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Maps a SalomUy ad's native fields (<c>salomuy.ad.v1</c>) to the resale apartment projection its catalog route
/// implies; the listing prompt receives none of its attributes and no seller.</summary>
public sealed partial class SalomUySourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => SalomUyListingFields.Schema;

    /// <inheritdoc />
    public bool ShouldPromptAttributes => false;

    /// <inheritdoc />
    public string Seller(JsonElement fields) => "";

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var url = input.Native("url");
        input.Record("/property/type", url, "listingRoute");
        input.Record("/property/marketSegmentType", url, "listingRoute");
        input.Record("/offers/0/transactionType", url, "listingRoute");

        var unit = new ListingUnit(
            Rooms: input.Count("/unit/rooms", input.Native("roomCount"), 1, 250),
            Floor: input.Count("/unit/floor", input.Native("floor"), -20, 300),
            BuildingFloors: input.Count("/unit/buildingFloors", input.Native("buildingFloors"), 1, 300),
            TotalAreaM2: input.Area("/unit/totalAreaM2", input.Native("areaSquareMetres")));
        input.CheckMeasurements(unit, ListingPropertyType.Apartment);

        var currencyField = input.Native("currency");
        var currency = ListingFieldInput.Currency(currencyField?.Raw);

        if (currency is not null) input.Record("/offers/0/price/currency", currencyField, "sourceField");
        else input.Reject("/offers/0/price/currency", currencyField, "unknownCurrency");

        var price = input.Money(input.Native("priceAmount"), currency, null);
        var place = input.Place(input.Native("city"), input.Native("district"), input.Native("addressText"), null, null);

        return new()
        {
            Property = new(ListingPropertyType.Apartment, ListingMarketSegmentType.Resale),
            Unit = unit,
            Offers = [new(ListingTransactionType.Sale, Price: price)],
            Place = place,
            Mapping = input.Mapping,
        };
    }
}
