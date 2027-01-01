using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Checks the five rental terms of <c>extract-listing@2</c>, term by term.</summary>
/// <remarks>Described in <c>engineering/development/extraction.md</c>.</remarks>
internal static partial class RentalTermEvidence
{
    /// <summary>Checks each term of <paramref name="answer"/> on its own; a failing term becomes unknown.</summary>
    /// <param name="answer">The model's terms.</param>
    /// <param name="description">The text the quotes must come from.</param>
    /// <param name="visibleLength">How much of <paramref name="description"/> the model read.</param>
    internal static (ListingRentalTerms Answer, IReadOnlyList<string> Rejected) CheckListingTerms(
        ListingRentalTerms answer,
        string description,
        int visibleLength)
    {
        var rejected = new List<string>();
        var deposit = Keep(answer.Deposit, VerifyDeposit(MapTerm(answer.Deposit, ToDeposit), description, visibleLength, conventionalUnits: true),
            "deposit", rejected);
        var minimum = Keep(answer.MinimumStay, VerifyMinimumStay(MapTerm(answer.MinimumStay, ToDuration), description, visibleLength),
            "minimumStay", rejected);
        var advance = Keep(answer.AdvanceRent, VerifyAdvanceRent(MapTerm(answer.AdvanceRent, ToAdvance), description, visibleLength, conventionalUnits: true),
            "advanceRent", rejected);
        var utilities = Keep(answer.Utilities, VerifyUtilities(MapTerm(answer.Utilities, ToUtilities), description, visibleLength),
            "utilities", rejected);
        var commission = Keep(answer.Commission, VerifyCommission(answer.Commission, description, visibleLength), "commission", rejected);
        return (new ListingRentalTerms(deposit, advance, utilities, minimum, commission), rejected);
    }

    private static bool VerifyCommission(
        RentalTerm<ListingCommission>? term,
        string description,
        int visibleLength)
    {
        return Verify(term, description, visibleLength, CommissionCue(), IsCommission);
    }

    private static bool IsCommission(
        ListingCommission value,
        string quote,
        Regex cue)
    {
        // A keycap is a digit plus presentation marks; compare its numeric value, keep the stored quote.
        quote = KeycapDigitSuffix().Replace(quote, string.Empty);

        if (value.Percent is { } percent)
        {
            if (value.Amount is not null || value.CurrencyType is not null || value.RentMultiple is not null || percent is <= 0 or > 100)
                return false;

            var found = PercentValue().Matches(quote);
            var labels = cue.Matches(quote);
            return found.All(match => CountOf(match.Groups["count"].Value) == percent)
                && found.Any(match => IsConnected(quote, labels, match));
        }
        if (PercentValue().IsMatch(quote))
            return false;
        if (value is { Amount: null, CurrencyType: null, RentMultiple: null })
            return !Quantity().IsMatch(quote) && (CommissionCharged().IsMatch(quote) || RequiredPayment().IsMatch(quote));

        return IsPayment(value.Amount, CurrencyName(value.CurrencyType), value.RentMultiple, quote, cue, conventionalUnits: true);
    }

    /// <summary>Maps a term's claims to the version-2 value types; null when one claim cannot be read.</summary>
    private static RentalTerm<TTo>? MapTerm<TFrom, TTo>(RentalTerm<TFrom>? term, Func<TFrom, TTo?> map)
        where TFrom : class
        where TTo : class
    {
        if (term?.Claims is null)
            return null;

        var claims = new List<RentalClaim<TTo>>();
        foreach (var claim in term.Claims)
        {
            if (claim is null)
                return null;

            TTo? value = null;

            if (claim.Value is not null && (value = map(claim.Value)) is null)
                return null;

            claims.Add(new RentalClaim<TTo>(claim.Evidence, value));
        }

        return new RentalTerm<TTo>(term.Status, claims);
    }

    private static RentalDeposit ToDeposit(ListingDeposit value)
    {
        return new(value.Amount, CurrencyName(value.CurrencyType), value.RentMultiple);
    }

    private static RentalAdvance? ToAdvance(ListingAdvance value)
    {
        if (value.Duration is null)
            return new RentalAdvance(value.Amount, CurrencyName(value.CurrencyType), value.RentMultiple, null);

        return ToDuration(value.Duration) is { } duration
            ? new RentalAdvance(value.Amount, CurrencyName(value.CurrencyType), value.RentMultiple, duration) : null;
    }

    private static RentalDuration? ToDuration(ListingDuration value)
    {
        return value.UnitType switch
        {
            ListingDurationUnitType.Night => new RentalDuration(value.Count, RentalDurationUnitType.Night),
            ListingDurationUnitType.Day => new RentalDuration(value.Count, RentalDurationUnitType.Day),
            ListingDurationUnitType.Week => new RentalDuration(value.Count, RentalDurationUnitType.Week),
            ListingDurationUnitType.Month => new RentalDuration(value.Count, RentalDurationUnitType.Month),
            ListingDurationUnitType.Year => new RentalDuration(value.Count, RentalDurationUnitType.Year),
            _ => null,
        };
    }

    private static RentalUtilities? ToUtilities(ListingUtilities value)
    {
        return value.BillingType switch
        {
            ListingUtilitiesBillingType.Included => new RentalUtilities(RentalUtilitiesBillingType.Included),
            ListingUtilitiesBillingType.Separate => new RentalUtilities(RentalUtilitiesBillingType.Separate),
            ListingUtilitiesBillingType.Partial => new RentalUtilities(RentalUtilitiesBillingType.Partial),
            _ => null,
        };
    }

    /// <summary>Names a currency as version 2 reads it; <c>unsure</c> and none read as no currency.</summary>
    private static string? CurrencyName(ListingCurrencyType? currency)
    {
        return currency switch
        {
            ListingCurrencyType.Usd => "USD",
            ListingCurrencyType.Uzs => "UZS",
            _ => null,
        };
    }

    private const string FeePercentDigitsPattern = @"(?:[0-9](?:[\uFE0E\uFE0F]?\u20E3)?){1,3}";

    [GeneratedRegex(@"\b(?:комм?[ие]сс?[а-я]*(?:\s+(?:агент?ств[ао]|ри[эе]лтора|маклера))?"
        + @"|komm?[ie]ss?[a-z']*|commission|vositachilik\s+haqq?i|воситачилик\s+ҳақи"
        + @"|(?:ри[эе]лторск|маклерск|агентск)[а-я]*\s+услуг[а-я]*|услуг[а-я]*\s+(?:ри[эе]лтор|маклер|агент)[а-я]*"
        + @"|(?<!\bкоммунальн[а-я]*\s+)услуги(?=\s*[:–-]?\s*" + FeePercentDigitsPattern + @"\s*%"
        + @"\s+с\s+первого\s+месяца\s+от\s+(?:стоимости|цены)\b)"
        + @"|(?<!\b(?:kommunal|коммунал(?:ьные)?)\s+)(?:xizmat\s+[hx]aqq?i|хизмат\s+[ҳх]аққ?и)(?:\s+(?:mavjud|bor|мавжуд|бор))?"
        + @"|(?:broker|agent)\s+fee"
        + @"|(?:makler(?:lik)?|rieltor|reltor)\s+(?:[hx]izmat(?:i(?:miz)?|lari)?|uslug[ai]|haqq?i)(?:\s+(?:mavjud|bor))?"
        + @"|(?:маклер(?:лик)?|ри[эе]лтор(?:лик)?)\s+(?:хизмат(?:и(?:миз)?|лари)?|услуг[аи]|[ҳх]аққ?и)(?:\s+(?:мавжуд|бор))?"
        + @"|(?:маклер(?:ск[а-я]*)?|ри[эе]лтор(?:ск[а-я]*)?|makler(?:skiy|ski)?)"
        + @"(?=\s*[:–—-]?\s*" + FeePercentDigitsPattern + @"\s*(?:%|foiz\b|фоиз\b)(?:[^\S\r\n]*(?:[\r\n,.;!)\u001e]|$)|\s+(?:от|за)\b)))\b",
        PatternOptions)]
    private static partial Regex CommissionCue();

    [GeneratedRegex(@"(?<=[0-9])[\uFE0E\uFE0F]?\u20E3", PatternOptions)]
    private static partial Regex KeycapDigitSuffix();

    [GeneratedRegex(@"(?<![\p{L}\d])(?<count>" + NumberPattern + @")\s*(?:%|процент(?:ов|а)?(?![\p{L}])|проц(?![\p{L}])|foiz\w*|фоиз\w*|percent(?![\p{L}]))", PatternOptions)]
    private static partial Regex PercentValue();

    [GeneratedRegex(@"\b(?:есть|да|имеется|присутствует|взимается|берется|yes|bor|mavjud|olinadi|бор|мавжуд|олинади)\b", PatternOptions)]
    private static partial Regex CommissionCharged();
}
