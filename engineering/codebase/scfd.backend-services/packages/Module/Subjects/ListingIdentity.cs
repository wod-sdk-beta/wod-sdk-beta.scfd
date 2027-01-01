namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents a price an offer asks: its amount, currency and, for a rent, its period.</summary>
internal sealed record ListingPrice(
    decimal Amount,
    string? Currency,
    string? Period);

/// <summary>Represents what identifies an offered thing across ads: offer, path, place, item facts, prices.</summary>
internal sealed record ListingFacts
{
    internal string? OfferType { get; init; }
    internal IReadOnlyList<string> CategoryPath { get; init; } = [];
    internal string? City { get; init; }
    internal string? District { get; init; }
    internal int? Rooms { get; init; }
    internal decimal? AreaM2 { get; init; }
    internal int? Floor { get; init; }
    internal int? Floors { get; init; }
    internal string? Building { get; init; }
    internal int? YearBuilt { get; init; }
    internal IReadOnlyList<ListingPrice> Prices { get; init; } = [];
}

/// <summary>Scores whether an ad offers the same thing as a listing, 0 to 1.</summary>
/// <remarks>Described in <c>packages/Module/Subjects/subjects.md</c>.</remarks>
internal static class ListingIdentity
{
    /// <summary>Holds the condition stored listing facts <c>e.facts</c> meet unless an item fact rules them out.</summary>
    /// <remarks>Must rule out just what <see cref="Score"/> does: change the two together.</remarks>
    internal static readonly string ItemAgreesSql = $"""
        {FactAgreesSql("rooms")} AND {FactAgreesSql("floor")} AND {FactAgreesSql("floors")} AND {FactAgreesSql("yearBuilt")}
        AND (abs(@areaM2-(e.facts->'item'->>'areaM2')::numeric)>(e.facts->'item'->>'areaM2')::numeric*@areaTolerance) IS NOT TRUE
        """;

    /// <summary>Scores an ad against a listing.</summary>
    /// <param name="ad">The ad's facts.</param>
    /// <param name="listing">The listing's merged facts and its offers' prices.</param>
    /// <param name="sameAuthor">Whether an offer of the listing has the ad's author on the ad's source.</param>
    /// <param name="options">The area tolerance and price band.</param>
    internal static double Score(
        ListingFacts ad,
        ListingFacts listing,
        bool sameAuthor,
        SubjectOptions options)
    {
        if (!IsAgreeing(ad.OfferType, listing.OfferType) || !IsPathAgreeing(ad.CategoryPath, listing.CategoryPath))
            return 0;

        double score = 0;
        if (HasBoth(ad.City, listing.City))
        {
            if (!SubjectNames.IsSamePlace(SubjectNames.PlaceKey(ad.City), SubjectNames.PlaceKey(listing.City)))
                return 0;

            score += 0.05;
        }
        if (HasBoth(ad.District, listing.District))
        {
            if (!SubjectNames.IsSamePlace(SubjectNames.PlaceKey(ad.District), SubjectNames.PlaceKey(listing.District)))
                return 0;

            score += 0.2;
        }
        if (ad.AreaM2 is { } area && listing.AreaM2 is { } known)
        {
            if (Math.Abs(area - known) > known * (decimal)options.ListingAreaTolerance)
                return 0;

            score += 0.3;
        }
        foreach (var (left, right, weight) in new (object? Left, object? Right, double Weight)[]
                 {
                     (ad.Rooms, listing.Rooms, 0.2), (ad.Floor, listing.Floor, 0.1), (ad.Floors, listing.Floors, 0.05),
                     (ad.YearBuilt, listing.YearBuilt, 0.1),
                 })
        {
            if (left is null || right is null)
                continue;
            if (!left.Equals(right))
                return 0;

            score += weight;
        }
        foreach (var (left, right, weight) in new (string? Left, string? Right, double Weight)[]
                 {
                     (ad.Building, listing.Building, 0.15),
                 })
        {
            if (!HasBoth(left, right))
                continue;
            if (SubjectNames.Key(left) != SubjectNames.Key(right))
                return 0;

            score += weight;
        }
        if (ad.CategoryPath.Count > 0 && listing.CategoryPath.Count > 0)
            score += 0.05;
        score += Band(ad.Prices, listing.Prices, options.ListingPriceBand);
        if (sameAuthor)
            score += 0.2;

        return Math.Clamp(score, 0, 1);
    }

    // The stored side is written as ix_subjects_listing_item holds it, or the index would not serve it.
    private static string FactAgreesSql(string fact)
    {
        return $"(CAST(@{fact} AS int) IS NULL OR COALESCE(e.facts->'item'->'{fact}','null') IN ('null',to_jsonb(CAST(@{fact} AS int))))";
    }

    /// <summary>Scores the price against the listing's offers: +0.15 inside the band, -0.2 outside.</summary>
    private static double Band(
        IReadOnlyList<ListingPrice> ad,
        IReadOnlyList<ListingPrice> listing,
        double band)
    {
        foreach (var price in ad)
        {
            var same = listing.Where(offer => IsSame(offer.Currency, price.Currency) && IsSame(offer.Period, price.Period)).ToArray();

            if (same.Length == 0 || price.Amount <= 0)
                continue;

            decimal low = same.Min(offer => offer.Amount) * (decimal)(1 - band);
            decimal high = same.Max(offer => offer.Amount) * (decimal)(1 + band);
            return price.Amount >= low && price.Amount <= high ? 0.15 : -0.2;
        }

        return 0;
    }

    private static bool IsAgreeing(string? left, string? right)
    {
        return left is null || right is null || left == right;
    }

    private static bool HasBoth(string? left, string? right)
    {
        return !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right);
    }

    private static bool IsSame(string? left, string? right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether two category paths agree: either is unknown, or one is a prefix of the other.</summary>
    private static bool IsPathAgreeing(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        int shared = Math.Min(left.Count, right.Count);
        for (int index = 0; index < shared; index++)
            if (SubjectNames.Key(left[index]) != SubjectNames.Key(right[index]))
                return false;

        return true;
    }
}
