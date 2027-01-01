using System.Globalization;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Maps a listing answer to the facts, offer and price spread its subject keeps, and stored facts back.</summary>
internal static class ListingFactsMapper
{
    /// <summary>Returns the facts of an ad that compare it with a listing.</summary>
    internal static ListingFacts FactsOf(ExtractListingAnswer answer)
    {
        return new()
        {
            OfferType = OfferType(answer.OfferType), CategoryPath = answer.CategoryPath ?? [], City = SubjectJson.Clean(answer.Location?.City),
            District = SubjectJson.Clean(answer.Location?.District), Rooms = answer.Item?.Rooms, AreaM2 = answer.Item?.AreaM2?.Total, Floor = answer.Item?.Floor,
            Floors = answer.Item?.Floors, Building = SubjectJson.Clean(answer.Item?.Building), YearBuilt = answer.Item?.YearBuilt,
            Prices = answer.Price is { BasisType: null } price
                ? [new ListingPrice(price.Amount, CurrencyCode(price.CurrencyType), PeriodName(price.PeriodType))] : [],
        };
    }

    /// <summary>Reads a listing's merged facts and its offers' price range back into comparable facts.</summary>
    internal static ListingFacts FactsOf(JsonObject facts)
    {
        var prices = new List<ListingPrice>();
        if (facts["priceSpread"] is JsonArray spread)
            foreach (var band in spread)
                foreach (var bound in new[] { "min", "max" })
                    if (SubjectJson.Number(band, bound) is { } amount)
                        prices.Add(new(amount, SubjectJson.Text(band, "currency"), SubjectJson.Text(band, "period")));

        return new ListingFacts
        {
            OfferType = SubjectJson.Text(facts, "offerType"),
            CategoryPath = facts["categoryPath"] is JsonArray path ? [.. path.Select(step => step?.GetValue<string>()).OfType<string>()] : [],
            City = SubjectJson.Text(facts, "location", "city"), District = SubjectJson.Text(facts, "location", "district"),
            Rooms = (int?)SubjectJson.Number(facts, "item", "rooms"), AreaM2 = SubjectJson.Number(facts, "item", "areaM2"),
            Floor = (int?)SubjectJson.Number(facts, "item", "floor"), Floors = (int?)SubjectJson.Number(facts, "item", "floors"),
            Building = SubjectJson.Text(facts, "item", "building"), YearBuilt = (int?)SubjectJson.Number(facts, "item", "yearBuilt"),
            Prices = prices,
        };
    }

    /// <summary>Returns the facts of an ad as its listing stores them.</summary>
    internal static JsonObject FactsJson(ExtractListingAnswer answer)
    {
        var item = answer.Item;
        var facts = new JsonObject
        {
            ["title"] = SubjectJson.Clean(answer.Title),
            ["offerType"] = OfferType(answer.OfferType),
            ["categoryPath"] = new JsonArray([.. (answer.CategoryPath ?? []).Select(step => (JsonNode?)JsonValue.Create(step))]),
            ["location"] = new JsonObject
            {
                ["district"] = SubjectJson.Clean(answer.Location?.District), ["city"] = SubjectJson.Clean(answer.Location?.City),
                ["cityKey"] = CityKey(answer.Location?.City),
            },
            ["item"] = new JsonObject
            {
                ["rooms"] = item?.Rooms, ["areaM2"] = item?.AreaM2?.Total, ["floor"] = item?.Floor, ["floors"] = item?.Floors,
                ["building"] = SubjectJson.Clean(item?.Building), ["yearBuilt"] = item?.YearBuilt,
            },
            ["price"] = answer.Price is { BasisType: null } ? Price(answer.Price) : null,
        };
        if (answer.PropertyType is { } kind && kind != ListingType.Unsure)
            facts["propertyType"] = SubjectJson.AnswerWire(kind);
        if (answer.Space is { } space)
            facts["space"] = new JsonObject
            {
                ["use"] = space.UseType is { } use ? SubjectJson.AnswerWire(use) : null,
                ["level"] = space.Level is { } level ? SubjectJson.AnswerWire(level) : null,
                ["commercialType"] = space.CommercialType is { } commercial ? SubjectJson.AnswerWire(commercial) : null,
            };

        return facts;
    }

    /// <summary>Returns the key a listing's city compares by, or null when it has none.</summary>
    internal static string? CityKey(string? city)
    {
        return SubjectNames.PlaceKey(city) is { Length: > 0 } key ? key : null;
    }

    /// <summary>Returns what an ad offers: its author, price, link and source.</summary>
    internal static JsonObject Offer(SubjectPost post, ExtractListingAnswer answer)
    {
        return new()
        {
            ["authorKind"] = SubjectJson.AnswerWire(answer.Author?.Type ?? ListingAuthorType.Unknown),
            ["authorKey"] = post.AuthorKey,
            ["price"] = Price(answer.Price),
            ["link"] = post.Url,
            ["contentSourceId"] = post.ContentSourceId?.ToString("D"),
            ["contentSource"] = post.ContentSource,
            ["externalKey"] = post.ExternalKey,
            ["firstSeenAt"] = post.FirstSeenAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        };
    }

    /// <summary>Computes the price spread over each author's latest offer, per currency and period.</summary>
    internal static JsonArray Spread(IEnumerable<(Guid PostId, JsonObject Offer)> offers)
    {
        var latest = offers.GroupBy(row => SubjectJson.Text(row.Offer, "authorKey") ?? row.PostId.ToString("D")).Select(group => group.Last().Offer);
        var bands = latest
            .Where(offer => SubjectJson.Text(offer, "price", "basis") is null)
            .Select(offer => (Amount: SubjectJson.Number(offer, "price", "amount"), Currency: SubjectJson.Text(offer, "price", "currency"),
                Period: SubjectJson.Text(offer, "price", "period")))
            .Where(price => price.Amount is > 0)
            .GroupBy(price => (price.Currency, price.Period))
            .OrderBy(group => group.Key.Currency, StringComparer.Ordinal).ThenBy(group => group.Key.Period, StringComparer.Ordinal);
        return new JsonArray([.. bands.Select(group => (JsonNode?)new JsonObject
        {
            ["currency"] = group.Key.Currency, ["period"] = group.Key.Period, ["min"] = group.Min(price => price.Amount),
            ["max"] = group.Max(price => price.Amount), ["offers"] = group.Count(),
        })]);
    }

    private static JsonObject? Price(ListingAsk? ask)
    {
        if (ask is null)
            return null;

        var price = new JsonObject { ["amount"] = ask.Amount, ["currency"] = CurrencyCode(ask.CurrencyType), ["period"] = PeriodName(ask.PeriodType) };
        if (ask.BasisType is { } basis)
            price["basis"] = SubjectJson.AnswerWire(basis);

        return price;
    }

    private static string? OfferType(ListingOfferType type)
    {
        return type == ListingOfferType.Unsure ? null : SubjectJson.AnswerWire(type);
    }

    /// <summary>Names a price's currency as the facts keep it (<c>USD</c>, <c>UZS</c>); unsure has none.</summary>
    private static string? CurrencyCode(ListingCurrencyType currency)
    {
        return currency switch
        {
            ListingCurrencyType.Usd => "USD",
            ListingCurrencyType.Uzs => "UZS",
            _ => null,
        };
    }

    /// <summary>Names a rent price's period as the answer writes it; none and an unsure period read as none.</summary>
    private static string? PeriodName(ListingAskPeriodType? period)
    {
        return period is { } named && named != ListingAskPeriodType.Unsure ? SubjectJson.AnswerWire(named) : null;
    }
}
