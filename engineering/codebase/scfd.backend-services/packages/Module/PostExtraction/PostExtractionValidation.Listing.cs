using System.Globalization;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Checks a listing answer: its price, item, landmarks and rental terms.</summary>
internal static partial class PostExtractionValidation
{
    /// <summary>Checks an <c>extract-listing</c> answer (schema version 2).</summary>
    internal static ValidatedExtraction ValidateListing(
        ExtractListingAnswer answer,
        ExtractionCorpus corpus,
        ExtractionTags tags)
    {
        var flags = ModelFlags(answer.Flags);
        Unsure(answer.PropertyType == ListingType.Unsure, "propertyType", flags);
        Unsure(answer.OfferType == ListingOfferType.Unsure, "offerType", flags);
        Unsure(answer.FurnishedType == ListingFurnishedType.Unsure, "furnishedType", flags);
        Unsure(answer.Author?.Type == ListingAuthorType.Unsure, "author", flags);

        var price = ListingPrice(answer, corpus, flags);

        var category = (answer.CategoryPath ?? []).Select(step => Clip(ContactScrub.Apply(step?.Trim()), 80)).OfType<string>()
            .Where(step => step.Length > 0).Take(6).ToList();
        var location = answer.Location ?? new ListingLocation(null, null, null);
        var item = Item(answer.Item, flags);
        var space = CheckSpace(answer, corpus, flags);
        if (space?.Level is not null && item.Floor is > 0)
        {
            flags.Add(new("item.floor", "the numbered floor conflicts with the advertised level", item.Floor.Value.ToString(CultureInfo.InvariantCulture)));
            item = item with { Floor = null };
        }
        var propertyType = CheckPropertyType(answer, space, corpus, flags);

        var apartment = Picks(answer.ApartmentAmenities, ListingApartmentAmenityType.Unsure, "apartmentAmenities", flags);
        var nearby = Picks(answer.NearbyAmenities, ListingNearbyAmenityType.Unsure, "nearbyAmenities", flags);
        var accepted = Picks(answer.AcceptedTenants, ListingTenantType.Unsure, "acceptedTenants", flags);
        var excluded = Picks(answer.ExcludedTenants, ListingTenantType.Unsure, "excludedTenants", flags);

        var landmarks = new List<ListingLandmark>();
        foreach (var landmark in answer.Landmarks ?? [])
        {
            if (landmarks.Count >= MaxLandmarks || landmark is null)
                break;
            if (Text(landmark.Name, 120, "landmarks", flags) is not { } name
                || Evidence(landmark.Evidence, corpus, "landmarks", flags) is not { } quote)
                continue;

            Unsure(landmark.Type == ListingLandmarkType.Unsure, "landmarks", flags);
            if (!landmarks.Any(known => known.Type == landmark.Type && known.Name == name))
                landmarks.Add(landmark with { Name = name, Evidence = quote });
        }

        ListingRentalTerms? terms = null;
        if (answer.RentalTerms is { } stated && answer.OfferType == ListingOfferType.Rent
            && IsUnder(tags.Primary, PostExtractionConstants.RealEstateDomain))
        {
            var (source, visible) = corpus.TermSource();
            var (checkedTerms, rejected) = RentalTermEvidence.CheckListingTerms(stated, source, visible);
            terms = checkedTerms;
            flags.AddRange(rejected.Select(field => new PostTagsFlag($"rentalTerms.{field}", "a claim's quote or value did not match the post", null)));
            UnsureClaims(checkedTerms, flags);
        }

        var relation = Relation(answer.Relation, flags);
        var validated = answer with
        {
            Title = Text(answer.Title, 200, "title", flags) ?? "",
            CategoryPath = category,
            PropertyType = propertyType,
            Price = price,
            Item = item,
            Space = space,
            ApartmentAmenities = apartment,
            NearbyAmenities = nearby,
            Location = new(Text(location.District, 80, "location", flags), Text(location.City, 80, "location", flags),
                Text(location.Address, 160, "location", flags)),
            Landmarks = landmarks,
            Author = new(answer.Author?.Type ?? ListingAuthorType.Unknown),
            Relation = relation,
            RentalTerms = terms,
            AcceptedTenants = accepted,
            ExcludedTenants = excluded,
            Flags = [.. flags.Take(MaxFlags)],
        };
        return new(JsonSerializer.SerializeToElement(validated, EvidenceWire.Options), Name(relation.RoleType), validated.Flags);
    }

    /// <summary>Checks a listing's asking price; the captured quote may back the same amount and currency.</summary>
    private static ListingAsk? ListingPrice(
        ExtractListingAnswer answer,
        ExtractionCorpus corpus,
        List<PostTagsFlag> flags)
    {
        if (answer.InvalidReasonType is not null || answer.Price is not { } ask)
            return null;

        int priorFlagCount = flags.Count;
        string? evidence = Price(ask.Amount, ask.Evidence, corpus, "price", flags);
        if (evidence is null && corpus.ListedPrice is { } listed
            && listed.Amount == ask.Amount && ask.CurrencyType != ListingCurrencyType.Unsure
            && string.Equals(listed.Currency?.Trim(), ask.CurrencyType.ToString(), StringComparison.OrdinalIgnoreCase)
            && corpus.Prices is { } listedEvidence && RentalTermEvidence.HasStatedAmount(listedEvidence, ask.Amount))
        {
            evidence = listedEvidence;
            flags.RemoveRange(priorFlagCount, flags.Count - priorFlagCount);
        }

        if (evidence is null)
            return null;

        string? rate = PriceRateEvidence(ask, evidence, corpus);

        if (ask.BasisType is not null && rate is null)
        {
            flags.Add(new("price.basisType", "the quote does not state a rate per square metre", null));
            return null;
        }

        Unsure(ask.CurrencyType == ListingCurrencyType.Unsure, "price.currencyType", flags);
        Unsure(ask.PeriodType == ListingAskPeriodType.Unsure, "price.periodType", flags);
        return ask with { Evidence = rate ?? evidence, BasisType = rate is null ? null : ListingPriceBasisType.PerSquareMeter };
    }

    /// <summary>Clamps the unit's numbers, drops an area above the total and flags a floor above the floors.</summary>
    private static ListingItem Item(ListingItem? stated, List<PostTagsFlag> flags)
    {
        var item = stated ?? new ListingItem(null, null, null, null, null, new ListingAreas(null, null, null), null, null, null,
            new ListingBathrooms(null, null), null, null);
        var areas = item.AreaM2 ?? new ListingAreas(null, null, null);
        decimal? total = Area(areas.Total), living = Area(areas.Living), kitchen = Area(areas.Kitchen);
        if (total is { } whole)
        {
            if (living > whole)
            {
                flags.Add(new("item.areaM2.living", "an area above the total", living.Value.ToString(CultureInfo.InvariantCulture)));
                living = null;
            }
            if (kitchen > whole)
            {
                flags.Add(new("item.areaM2.kitchen", "an area above the total", kitchen.Value.ToString(CultureInfo.InvariantCulture)));
                kitchen = null;
            }
        }
        int? floor = Range(item.Floor, -5, 300), floors = Range(item.Floors, 1, 300);
        if (floor > floors)
            flags.Add(new("item.floor", "the floor is above the building's floors", floor.Value.ToString(CultureInfo.InvariantCulture)));
        var bathrooms = item.Bathrooms ?? new ListingBathrooms(null, null);
        Unsure(item.PropertyType == ListingMarketType.Unsure, "item.propertyType", flags);
        Unsure(item.BuildingType == ListingBuildingType.Unsure, "item.buildingType", flags);
        Unsure(item.LayoutType == ListingRoomLayoutType.Unsure, "item.layoutType", flags);
        Unsure(bathrooms.Type == ListingBathroomType.Unsure, "item.bathrooms.type", flags);
        Unsure(item.RenovationLevel == ListingRenovationLevel.Unsure, "item.renovationLevel", flags);
        return new(item.PropertyType, item.BuildingType, Range(item.YearBuilt, 1800, 2100), Range(item.Rooms, 0, 100), item.LayoutType,
            new ListingAreas(total, living, kitchen), floor, floors, item.CeilingM is > 0 and <= 20 ? item.CeilingM : null,
            new ListingBathrooms(Range(bathrooms.Count, 0, 20), bathrooms.Type), item.RenovationLevel, Text(item.Building, 80, "item", flags));
    }

    /// <summary>Removes duplicates from a pick list and flags an <c>unsure</c> one.</summary>
    private static List<T> Picks<T>(
        IReadOnlyList<T>? values,
        T unsure,
        string field,
        List<PostTagsFlag> flags) where T : struct, Enum
    {
        var picks = (values ?? []).Distinct().ToList();
        Unsure(picks.Contains(unsure), field, flags);
        return picks;
    }

    /// <summary>Flags a kept rental claim that holds an <c>unsure</c> currency, unit or billing.</summary>
    private static void UnsureClaims(ListingRentalTerms terms, List<PostTagsFlag> flags)
    {
        Unsure(terms.Deposit.Claims.Any(claim => claim.Value?.CurrencyType == ListingCurrencyType.Unsure), "rentalTerms.deposit", flags);
        Unsure(terms.AdvanceRent.Claims.Any(claim => claim.Value?.CurrencyType == ListingCurrencyType.Unsure
            || claim.Value?.Duration?.UnitType == ListingDurationUnitType.Unsure), "rentalTerms.advanceRent", flags);
        Unsure(terms.Utilities.Claims.Any(claim => claim.Value?.BillingType == ListingUtilitiesBillingType.Unsure), "rentalTerms.utilities", flags);
        Unsure(terms.MinimumStay.Claims.Any(claim => claim.Value?.UnitType == ListingDurationUnitType.Unsure), "rentalTerms.minimumStay", flags);
        Unsure(terms.Commission.Claims.Any(claim => claim.Value?.CurrencyType == ListingCurrencyType.Unsure), "rentalTerms.commission", flags);
    }

    private static decimal? Area(decimal? value)
    {
        return value is > 0 and <= 1_000_000 ? value : null;
    }

    private static int? Range(
        int? value,
        int min,
        int max)
    {
        return value is { } number && number >= min && number <= max ? number : null;
    }
}
