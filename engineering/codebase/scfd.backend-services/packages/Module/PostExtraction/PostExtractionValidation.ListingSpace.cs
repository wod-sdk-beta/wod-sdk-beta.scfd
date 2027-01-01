using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

internal static partial class PostExtractionValidation
{
    private const string BasementWordPattern = @"(?<!\p{L})(?:подвал\p{L}*|(?<!semi[- ])basement|yer\s*to['’‘ʻʼ]?la\p{L}*|ер\s*т[ўу]ла\p{L}*)(?!\p{L})";
    private const string SemiBasementWordPattern = @"(?<!\p{L})(?:[цс]окол\p{L}*|полуподвал\p{L}*|(?:ts|s)okol\p{L}*|semi[- ]basement)(?!\p{L})";
    private const string SquareMetrePattern = @"(?:[mм]\s*[²2]|(?:кв\.?|kv\.?|sq\.?)\s*[mм]\.?|square met(?:er|re)s?|kvadrat metr(?:i)?)";
    private const string RateCurrencyPattern = @"(?:\$|usd\b|uzs\b|у\.?\s*е\.?(?!\p{L})|сум(?:ов)?\b|so['’ʻʼ]?m\b)";

    // Every repetition is capped, so a text of nothing but digits and separators costs no more than its length.
    private const string BlankPattern = @"[ \t]{0,20}";
    private const string RateAmountPattern = @"(?<amount>\d{1,15}(?:[.,\u00A0\u202F '’]\d{1,15}){0,6}(?:" + BlankPattern + @"(?:тыс\.?|млн\.?|ming|million|[kк]))?)";
    private const string RatePricePattern = @"(?:" + RateCurrencyPattern + BlankPattern + @")?" + RateAmountPattern + @"(?:" + BlankPattern + RateCurrencyPattern + @")?";
    private const RegexOptions ListingRegexOptions = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    /// <summary>Requires evidence for a basement; a converted dwelling without a housing type keeps it.</summary>
    private static ListingType? CheckPropertyType(
        ExtractListingAnswer answer,
        ListingSpace? space,
        ExtractionCorpus corpus,
        List<PostTagsFlag> flags)
    {
        var kind = answer.PropertyType;

        if (kind == ListingType.Basement && space?.Level is null)
        {
            if (answer.InvalidReasonType is not null)
                return null;

            Unsure(true, "propertyType", flags);
            return ListingType.Unsure;
        }
        if (space?.Level is not null && kind is ListingType.Commercial && space.CommercialType is null
            && GenericCommercialSpace().IsMatch(ListingTitle(corpus)))
            return ListingType.Basement;

        if (space is { Level: not null, UseType: ListingSpaceUseType.Residential } && kind is ListingType.Apartment or ListingType.House)
        {
            var visible = corpus.Text.AsSpan(0, Math.Min(corpus.Visible, corpus.Text.Length));

            if (ConvertedDwelling().IsMatch(visible) && !NamedDwelling().IsMatch(visible))
                return ListingType.Basement;
        }

        return kind;
    }

    /// <summary>Keeps a level stated for the offered unit, and the remaining advertised space facts.</summary>
    private static ListingSpace? CheckSpace(
        ExtractListingAnswer answer,
        ExtractionCorpus corpus,
        List<PostTagsFlag> flags)
    {
        if (answer.InvalidReasonType is not null)
            return null;

        var space = answer.Space ?? new ListingSpace(null, null, null);
        string visible = corpus.Text[..Math.Min(corpus.Visible, corpus.Text.Length)];
        string title = ListingTitle(corpus);
        bool rejectedLevel = false;
        if (space.Level is { } level)
        {
            var levelWord = level == ListingSpaceLevel.Basement ? BasementName() : SemiBasementName();
            if (space.LevelEvidence is not { Length: > 0 and <= MaxEvidence } quote || !levelWord.IsMatch(quote)
                || !(visible.Split('\n').Any(line => RentalTermEvidence.IsQuoted(quote, line, line.Length)
                        && !AccessoryLevel().Matches(line).Any(match => levelWord.IsMatch(match.Value)))
                    || corpus.Attributes?.Split('\n').Any(line => line == quote && LevelAttribute().IsMatch(line)) == true))
            {
                rejectedLevel = true;
                space = space with { Level = null };
            }
        }

        if ((space.Level is not null || answer.PropertyType == ListingType.Basement || GenericCommercialSpace().IsMatch(title))
            && !AccessoryLevel().IsMatch(title))
        {
            var semi = SemiBasementName().Match(title);
            if (semi.Success && space.Level != ListingSpaceLevel.SemiBasement)
                space = space with { Level = ListingSpaceLevel.SemiBasement, LevelEvidence = semi.Value };
            else if (space.Level is null)
            {
                var basement = BasementName().Match(title);
                if (basement.Success)
                    space = space with { Level = ListingSpaceLevel.Basement, LevelEvidence = basement.Value };
            }
        }
        if (space.Level is null && rejectedLevel)
            flags.Add(new("space.level", "the source does not quote the level of the offered space", null));
        if (space is { Level: not null, UseType: null } && ConvertedDwelling().IsMatch(visible))
            space = space with { UseType = ListingSpaceUseType.Residential };
        if (space.UseType is null && answer.PropertyType is ListingType.Apartment or ListingType.House)
        {
            if (OfficeOnly().IsMatch(visible))
                space = space with { UseType = ListingSpaceUseType.Commercial, CommercialType = ListingCommercialType.Office };
            else if (NamedDwelling().IsMatch(title) && !AdvertisedCommercialUse().IsMatch(visible))
                space = space with { UseType = ListingSpaceUseType.Residential };
        }
        if (space is { Level: not null, UseType: null } && GenericCommercialSpace().IsMatch(title))
            space = space with { UseType = ListingSpaceUseType.Commercial };

        if (space.UseType == ListingSpaceUseType.Residential && space.CommercialType is not null)
        {
            flags.Add(new("space.commercialType", "the commercial subtype conflicts with the advertised use", null));
            space = space with { CommercialType = null };
        }

        if (space.Level is null)
            space = space with { LevelEvidence = null };

        return space is { UseType: null, Level: null, CommercialType: null } ? null : space;
    }

    private static string ListingTitle(ExtractionCorpus corpus)
    {
        var visible = corpus.Text.AsSpan(0, Math.Min(corpus.Visible, corpus.Text.Length));
        int end = visible.IndexOf('\n');
        return (end < 0 ? visible : visible[..end]).ToString();
    }

    /// <summary>Finds the original rate wording when it qualifies the checked price amount.</summary>
    private static string? PriceRateEvidence(
        ListingAsk ask,
        string evidence,
        ExtractionCorpus corpus)
    {
        string? rate = RateIn(evidence, ask.Amount, null);

        if (rate is not null)
            return rate;

        // The sidebar may omit the area basis. When the quote comes from there, look for the same rate in the ad.
        bool captured = corpus.Prices is { } prices && RentalTermEvidence.IsQuoted(evidence, prices, prices.Length);
        string? requiredQuote = captured || ask.BasisType is not null ? null : evidence;
        return RateIn(corpus.Text[..Math.Min(corpus.Visible, corpus.Text.Length)], ask.Amount, requiredQuote)
            ?? RateIn(corpus.Attributes, ask.Amount, requiredQuote);
    }

    /// <summary>Finds the rate per square metre a text states for an amount; null when it states none.</summary>
    /// <param name="source">The text to read.</param>
    /// <param name="amount">The amount the rate must name.</param>
    /// <param name="quote">The quote the rate must stand in, or null for any place in the text.</param>
    internal static string? RateIn(
        string? source,
        decimal amount,
        string? quote)
    {
        return source is null
            ? null
            : PerAreaPrice().Matches(source).FirstOrDefault(match =>
                RentalTermEvidence.HasStatedAmount(match.Groups["amount"].Value, amount)
                && (quote is null || RentalTermEvidence.IsQuoted(quote, match.Value, match.Length)))?.Value;
    }

    [GeneratedRegex(BasementWordPattern, ListingRegexOptions)]
    private static partial Regex BasementName();

    [GeneratedRegex(SemiBasementWordPattern, ListingRegexOptions)]
    private static partial Regex SemiBasementName();

    [GeneratedRegex(@"\b(?:пере(?:делан|оборудован)\p{L}*\s+(?:под\s+жиль[её]|для\s+проживания)|уй\s+[қк]илинган|uy\s+qilingan|yashash\s+uchun\s+tayyorlangan)\b", ListingRegexOptions)]
    private static partial Regex ConvertedDwelling();

    [GeneratedRegex(@"\b(?:квартир\p{L}*|апартамент\p{L}*|студи(?:я|ю|и)|kvartir\p{L}*|flat|apartment|studio|коттедж\p{L}*|hovli|ҳовли|house)\b", ListingRegexOptions)]
    private static partial Regex NamedDwelling();

    [GeneratedRegex(@"\b(?:коммерческ\p{L}*|нежил\p{L}*)\s+помещени\p{L}*\b", ListingRegexOptions)]
    private static partial Regex GenericCommercialSpace();

    [GeneratedRegex(@"\b(?:только\s+под\s+офис|faqat\s+ofis\s+uchun)\b", ListingRegexOptions)]
    private static partial Regex OfficeOnly();

    [GeneratedRegex(@"\b(?:под\s+(?:офис|бизнес|магазин|коммерци\p{L}*)|(?:ofis|biznes|do['’ʻʼ]?kon)\s+uchun)\b", ListingRegexOptions)]
    private static partial Regex AdvertisedCommercialUse();

    [GeneratedRegex(@"\b(?:(?:вместе\s+)?с|рядом(?:\s+с)?|возле|with|near)\s+(?:a\s+)?(?:" + BasementWordPattern + "|" + SemiBasementWordPattern
        + @")|(?:" + BasementWordPattern + "|" + SemiBasementWordPattern + @")\s+(?:ham|ҳам|bilan|билан|included)\b", ListingRegexOptions)]
    private static partial Regex AccessoryLevel();

    [GeneratedRegex(@"^(?:этаж|уровень|floor|qavati?|қавати?)\s*:", ListingRegexOptions)]
    private static partial Regex LevelAttribute();

    [GeneratedRegex(@"(?<![\p{L}\d])(?:" + RatePricePattern + BlankPattern + @"(?:/|за\b|per\b)" + BlankPattern + @"(?:1" + BlankPattern + @")?" + SquareMetrePattern
        + @"|(?:(?:за|per)[ \t]{1,20})?(?:1" + BlankPattern + @")?" + SquareMetrePattern + BlankPattern + @"(?::|=|[–—-]|uchun\b)" + BlankPattern + RatePricePattern
        + @")(?![\p{L}\d])", ListingRegexOptions)]
    private static partial Regex PerAreaPrice();
}
