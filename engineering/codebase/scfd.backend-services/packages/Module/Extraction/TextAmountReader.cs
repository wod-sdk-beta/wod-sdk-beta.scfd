using System.Globalization;
using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Represents an amount a text states, its scale words applied.</summary>
/// <param name="Value">The amount, or the lower bound of a range.</param>
/// <param name="Max">The upper bound of a range; null for a single amount.</param>
/// <param name="Currency">The ISO 4217 code of the currency beside the amount; null when none is certain.</param>
/// <param name="Index">Where the amount starts in the text.</param>
/// <param name="Length">How many characters it takes, its currency included.</param>
internal readonly record struct TextAmount(
    decimal Value,
    decimal? Max,
    string? Currency,
    int Index,
    int Length);

/// <summary>Reads the amounts a free text states; an amount of unclear size is left out.</summary>
/// <remarks>Described in <c>packages/Module/Extraction/extraction.md</c> § Text prices.</remarks>
internal static partial class TextAmountReader
{
    /// <summary>Matches a conventional unit (<c>у.е.</c>, <c>y.e.</c>), which local ads use for US dollars.</summary>
    internal const string ConventionalUnitPattern = @"(?:[уy]\.\s?[еe]\.?|уе)";

    /// <summary>Matches a word that scales the number before it, in Russian, Uzbek or English.</summary>
    internal const string ScaleWordPattern = @"(?:тыс(?:яч[а-я]{0,3})?|тыщ[аиу]?|млрд|млн|миллиард(?:а|у|ов|ом|ами|ах)?|миллион(?:а|у|ов|ом|ами|ах)?"
        + "|ming|минг|milliard|million|mlrd|mln|thousand|billion)";

    /// <summary>Matches an Uzbek case suffix (<c>800 mingdan</c>), in Latin or Cyrillic.</summary>
    internal const string UzbekCaseSuffixPattern = "(?:gacha|ning|dan|lik|ga|da|ni|гача|нинг|дан|лик|га|да|ни)";

    /// <summary>Matches an Uzbek phone number, with its country code or without it.</summary>
    internal const string PhonePattern = @"(?:(?<!\d)(?:\+|00)?998(?:[\p{Zs}\-()]*\d){9}(?!\d)"
        + @"|(?<![\d$€])(?:\(?\d{2}\)?[\p{Zs}\-]?\d{3}[\p{Zs}\-]\d{2}[\p{Zs}\-]\d{2}|\d{3}\p{Zs}\d{2}\p{Zs}\d{2})(?!\d))";

    /// <summary>Matches a word for the people, seats or things a number counts.</summary>
    internal const string CountedWordPattern = @"(?:мест(?:а|о)?|человека?|чел|людей|участник(?:а|ов)|гост(?:ей|я)|зрител(?:ей|я)|посетител(?:ей|я)"
        + "|мастер(?:а|ов)|дизайнер(?:а|ов)|бренд(?:а|ов)|модел(?:и|ей)|показ(?:а|ов)|концерт(?:а|ов)|зал(?:а|ов)|kishi|nafar|киши|нафар"
        + "|seats|guests|people|persons|participants|visitors|artists|designers|brands|models|shows|halls)";

    /// <summary>Matches a word whose number is an address, a floor or an age, never a price.</summary>
    internal const string PlaceWordPattern = "(?:кв|квартал|кв-л|д|дом[еу]?|корп(?:ус)?|подъезд|эт|этаж|ул|улиц[аеы]|мкр|м-н|массив|школ[аеы]"
        + "|сад(?:ик)?|метро|маршрут|возраст|мест[ао]?|ряд|блок|kv|kvartal|mavze|uy|dom|qavat|maktab|daha|floor|apt|row|seat|age)";

    /// <summary>Matches a room or a stand, which a number may name and a price may follow.</summary>
    internal const string RoomWordPattern = "(?:квартир[аеу]|комнат[аеу]|офис[еа]?|зал[еау]?|стенд[еа]?|стол|павильон[еа]?|помещение|каб(?:инет[еа]?)?"
        + "|kvartira|xona|ofis|zal|stend|room|hall|office|booth|stand)";

    private const int LabelWindow = 40;
    private const RegexOptions PatternOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // Letters that look alike in Latin and Cyrillic mix freely: сум, cум, cym, so'm, sum, сўм, сом.
    private const string SumPattern = @"(?:s[oоuуў]['‘’ʻʼ`]?[mм]|(?!com)[cс][уyўoо][mм])(?:" + UzbekCaseSuffixPattern + "|ов|а|ы)?|[cс]умм(?:ов)?";
    private const string CurrencyPattern = @"(?:(?>\p{Zs}*)(?:(?<uzs>uzs|" + SumPattern + ")|(?<usd>usd|доллар(?:ов|а|ы|" + UzbekCaseSuffixPattern
        + ")?|dollars?" + UzbekCaseSuffixPattern + "?|" + ConventionalUnitPattern + @")|(?<eur>eur|euros?|evro|евро))(?!\p{L})"
        // A sign belongs to the number it touches, the one before it first.
        + @"|(?:(?<usd>\$)|(?<eur>€))|(?>\p{Zs}+)(?:(?<usd>\$)|(?<eur>€))(?!\d))";
    private const string AreaPattern = @"(?:(?:кв|kv|sq)\.?(?:\p{Zs}?[мm]\p{L}*|(?!\p{L}))|квадрат\p{L}*|kvadrat\p{L}*|square\p{Zs}met\p{L}*"
        + @"|сот(?:ок|ки|ка|ых)|sotix|метр\p{L}*|metr\p{L}*|(?:км|km)(?!\p{L})|[мm](?:[²2](?!\d)|(?![\p{L}\d²\-/])))";

    // Thousands groups may use a space, a dot, a comma or an apostrophe; the whole number is read, never its tail.
    private const string NumberPattern =
        @"(?>0[.,]\d{1,3}|(?:[1-9]\d{0,2}(?:[\p{Zs}.,'’]\d{3}(?!\d))+|\d+)(?:[.,]\d{1,2}(?!\d))?)(?!\d|[.,'’:]\d)";
    // "2к$450", "2к кв": a digit with "к" counts rooms.
    private const string RoomCountPattern = @"(?<=(?<!\d)\d)к(?:[$€]\d|\.?\p{Zs}?кв)";
    // Apart from its number "к" may be a preposition ("300 к оплате") and "т" a ton; "m" scales only after a currency sign.
    private const string ScalePattern = "(?!" + RoomCountPattern + @")(?:(?>\p{Zs}*)(?<scale>" + ScaleWordPattern + @")(?=(?:[-'’]?" + UzbekCaseSuffixPattern + @")?(?!\p{L}))\.?"
        + @"|(?>\p{Zs}*)(?<scale>k)(?!\p{L})|(?<scale>к)(?!\p{L})|(?>\p{Zs}*)(?:(?<scale>[кт])\.?(?=" + CurrencyPattern + @")|(?<scale>к)(?!\p{Zs}*[\p{L}\d]))"
        + @"|(?(sign)(?<scale>m)(?![\p{L}\d²])|(?!)))";
    private const string TermPattern = @"(?:(?<number>\d{1,3})(?>\p{Zs}*)(?<scale>" + ScaleWordPattern + @")\.?(?>\p{Zs}*)(?=\d)){0,2}(?<number>" + NumberPattern
        + ")" + ScalePattern + "?";
    private const string JoinPattern = @"(?>\p{Zs}*)(?:[-–—−]|до|to|[-'’]?(?:dan|дан)(?>\p{Zs}*)[-–—−]?)(?>\p{Zs}*)";
    private const string OtherDollarPattern = @"(?<!\p{L})(?:ca?|au?|hk|nz|sg?|nt|r|mx|(?:cad|aud|hkd|nzd|sgd|twd|mxd)\p{Zs}?)";
    // Words that leave a signed amount open: "$500 CAD", "$2 bn", "$1 500 чел".
    private const string OpenWordPattern = @"(?:(?<=[$€]\p{Zs}?\d\p{Zs}[1-9]\d{2}\p{Zs})" + CountedWordPattern
        + "|cad|aud|hkd|nzd|sgd|twd|mxd|brl|rub|kzt|canadian|australian|руб|рублей|bn|bln|mn|tn|b)";
    private const string PriceWordPattern = @"(?:(?:цен|стоим|аренд|оплат|плат|предоплат|бюджет|зарплат|оклад|доход|вход|билет|взнос|депозит|залог|аванс|тариф"
        + "|сумм|скидк|сезон|курс|сут|посуточ|ноч|narx|нарх|ijara|ижара|kirish|кириш|chipta|чипта|to['’‘ʻʼ`]?lov|тўлов|maosh|маош|oylik|ойлик|depozit|kun|tun"
        + @"|pric|cost|rent|rate|fee|ticket|entr|budget|salar|deposit)\p{L}*|от|до|за|по|в|на|из|[сc]|день|месяц|час|всего|итого|около|примерно|между"
        + "|from|for|about|around|between|only|vip|стандарт|usd|eur|uzs)";
    private const string LinkWordPattern = "(?:per|an?|for|at|and|or|за|в|на|и|или|для|oyiga|ойига|kuniga|кунига|" + UzbekCaseSuffixPattern + ")";

    /// <summary>Reads every amount of <paramref name="text"/>, with or without a currency, in text order.</summary>
    internal static IReadOnlyList<TextAmount> Read(string text)
    {
        // Fillers of the same length keep every index valid in the text.
        string readable = NotAnAmount().Replace(text, static match => new string('_', match.Length));
        var amounts = new List<TextAmount>();

        for (Match match = Amount().Match(readable); match.Success;)
            match = Amount().Match(readable, Add(readable, match, amounts));

        return amounts;
    }

    /// <summary>Returns the multiplier of a lowercase scale word (<c>тыс</c>, <c>mln</c>); 1 for none.</summary>
    internal static decimal ScaleOf(string word)
    {
        return word switch
        {
            "" => 1m,
            "mlrd" or "milliard" or "billion" or "млрд" => 1_000_000_000m,
            "m" or "mln" or "million" or "млн" => 1_000_000m,
            _ when word.StartsWith("миллиард", StringComparison.Ordinal) => 1_000_000_000m,
            _ when word.StartsWith("миллион", StringComparison.Ordinal) => 1_000_000m,
            _ => 1_000m,
        };
    }

    /// <summary>Adds what <paramref name="match"/> states and returns where the next reading starts.</summary>
    private static int Add(
        string text,
        Match match,
        List<TextAmount> amounts)
    {
        Group rest = match.Groups["rest"];
        string? before = CurrencyOf(match, "Before"), after = CurrencyOf(match, string.Empty);
        bool isUnclear = match.Groups["unclear"].Success;
        int end = match.Index + match.Length;
        Term[] terms = TermsOf(match);
        Term[] low = [.. terms.Where(term => !rest.Success || term.Index < rest.Index)], high = terms[low.Length..];

        int joined = JoinedCount(low, after ?? before);

        if (joined == 0)
            return end;
        if (joined < low.Length)
        {
            AddAmount(Sum(low[..joined]), null, before, match.Index, low[joined - 1].End);
            return low[joined].Index;
        }

        // "$500" beside another currency word leaves the size certain and the currency not.
        string? currency = after is null || before is null || before == after ? after ?? before : match.Groups["sign"].Length > 1 ? after : null;

        if (!rest.Success)
        {
            if (!isUnclear)
                AddAmount(Sum(low), null, currency, match.Index, end);

            return end;
        }

        // "5-7 млн": the scale word belongs to both bounds.
        bool isShared = low is [{ Scale: "" }] && high[0].Scale.Length > 0;
        decimal? min = isShared ? Scaled(low[0].Raw, high[0].Scale) : Sum(low), max = Sum(high);
        bool isClosed = after is not null || high[^1].Scale.Length > 0 || rest.Value[0] is '$' or '€' || !match.Groups["noun"].Success;
        bool isNumbered = IsNumbered(text, low[0], high[0], min, max);

        if (isClosed && !isNumbered && JoinedCount(high, currency) == high.Length && IsRange(low, min, high, max))
        {
            if (!isUnclear)
                AddAmount(min, max, currency, match.Index, end);

            return end;
        }
        if (!isNumbered && (before is not null || !isShared))
            AddAmount(Sum(low), null, before, match.Index, low[^1].End);

        return rest.Index;

        void AddAmount(
            decimal? value,
            decimal? upper,
            string? code,
            int start,
            int stop)
        {
            if (value is { } amount)
                amounts.Add(new TextAmount(amount, upper, code, start, stop - start));
        }
    }

    /// <summary>Counts the leading terms that make one amount (<c>1 млн 500 тыс</c>); 0 when it is unclear.</summary>
    private static int JoinedCount(Term[] terms, string? currency)
    {
        for (int index = 1; index < terms.Length; index++)
        {
            decimal unit = ScaleOf(terms[index - 1].Scale);

            if (terms[index].Value is not { } value || value >= unit)
                return index;
            if (terms[index].Scale.Length > 0 || value >= 10_000m)
                continue;

            // "15 ming 500 so'm" is 15 500; "1 млн 500 сум" and "2 тысячи 500 USD" have two readings.
            bool isRemainder = unit == 1_000m && value >= 100m;

            if (isRemainder && currency == "UZS")
                continue;

            return currency == "UZS" || (isRemainder && currency is not null) ? 0 : index;
        }

        return terms.Length;
    }

    /// <summary>Whether two joined numbers bound one price; a year, a date or a house number does not.</summary>
    private static bool IsRange(
        Term[] low,
        decimal? min,
        Term[] high,
        decimal? max)
    {
        if (min is not > 0 || !(min < max) || min * 100m < max)
            return false;
        if (low is not [{ Scale: "" } first])
            return true;
        if (Year().IsMatch(first.Raw))
            return first.Raw[^1] == '0' && PlainThousands().IsMatch(high[^1].Raw);

        return !ShortNumber().IsMatch(first.Raw)
            || (min * 10m >= max && (high[^1].Scale.Length > 0 || !Fraction().IsMatch(first.Raw) || Fraction().IsMatch(high[^1].Raw)));
    }

    /// <summary>Whether the word before a number makes it an address, a floor or the like, not a price.</summary>
    private static bool IsNumbered(
        string text,
        Term first,
        Term next,
        decimal? min,
        decimal? max)
    {
        if (first.Scale.Length > 0 || !PlaceNumber().IsMatch(first.Raw))
            return false;

        int start = Math.Max(0, first.Index - LabelWindow);
        Match label = Label().Match(text, start, first.Index - start);

        // "Дача 80 - 100$" may be a range; a number far below the price is not. A dash with no blank reaches further.
        decimal reach = next.Index - first.End == 1 ? 5m : 3m;

        return label.Groups["place"].Success || (label.Success && min * reach < max);
    }

    private static Term[] TermsOf(Match match)
    {
        CaptureCollection numbers = match.Groups["number"].Captures, scales = match.Groups["scale"].Captures;

        return [.. numbers.Select((number, index) =>
        {
            int next = index + 1 < numbers.Count ? numbers[index + 1].Index : int.MaxValue;
            var scale = scales.FirstOrDefault(word => word.Index > number.Index && word.Index < next);

            return new Term(number.Value, scale?.Value.ToLowerInvariant() ?? string.Empty, number.Index,
                scale is null ? number.Index + number.Length : scale.Index + scale.Length);
        })];
    }

    private static decimal? Sum(Term[] terms)
    {
        return terms.Any(term => term.Value is null) ? null : terms.Sum(term => term.Value);
    }

    private static string? CurrencyOf(Match match, string side)
    {
        return match.Groups["usd" + side].Success ? "USD"
            : match.Groups["eur" + side].Success ? "EUR" : match.Groups["uzs" + side].Success ? "UZS" : null;
    }

    /// <summary>Reads a number as people write it, times its scale word; null when the number is unclear.</summary>
    private static decimal? Scaled(string raw, string scale)
    {
        // "1,250 млн" is 1.25 or 1250 million, so it stays unread.
        if (scale.Length > 0 && OneGroup().IsMatch(raw)) return null;

        string value = GroupMark().Replace(raw, string.Empty);

        if (value.Length is 0 or > 18 || value is ['0', >= '0' and <= '9', ..]) return null;

        int last = value.LastIndexOfAny(['.', ',']);
        bool hasFraction = last >= 0 && (value.Length - last - 1 < 3 || value[0] == '0');
        string whole = Separator().Replace(hasFraction ? value[..last] : value, string.Empty);

        return decimal.TryParse(hasFraction ? $"{whole}.{value[(last + 1)..]}" : whole, NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out decimal amount) ? amount * ScaleOf(scale) : null;
    }

    /// <summary>Represents one number of an amount with the scale word after it.</summary>
    private readonly record struct Term(
        string Raw,
        string Scale,
        int Index,
        int End)
    {
        /// <summary>Gets the scaled number; null when it is unclear.</summary>
        internal decimal? Value => Scaled(Raw, Scale);
    }

    // \G lets the second number of a pair that is no range be read as its own amount.
    [GeneratedRegex(@"(?:(?<sign>(?<usdBefore>(?<!" + OtherDollarPattern + @")\$|(?<!\p{L})usd(?=\p{Zs}?\d))|(?<eurBefore>€|(?<!\p{L})eur(?=\p{Zs}?\d))|(?<uzsBefore>(?<!\p{L})uzs(?=\p{Zs}?\d)))\p{Zs}?)?"
        + @"(?:\G|(?<!\d|\d[.,:'’\-–—−]|[мm](?=2(?!\d))))" + TermPattern + "(?:" + JoinPattern + @"(?<rest>(?(sign)[$€]?\p{Zs}?)" + TermPattern + "))?"
        + "(?<unclear>(?(sign)(?!" + UzbekCaseSuffixPattern + @"(?!\p{L})|" + CurrencyPattern + @")\p{L}+|\p{Zs}?т(?![\p{L}\-/]))|(?(sign)\p{Zs}?(?:" + AreaPattern + "|" + OpenWordPattern + @"(?!\p{L}))|(?!)))?"
        + @"(?:(?=[\p{Zs}\-]?(?!" + LinkWordPattern + @"(?!\p{L}))(?<noun>\p{L})))?"
        + @"(?:(?:(?>\p{Zs}*)[-'’]?" + UzbekCaseSuffixPattern + @"(?!\p{L}))?" + CurrencyPattern + ")?", PatternOptions)]
    private static partial Regex Amount();

    // Phones, chains, areas, percents; then numbers beside a price: "№5", "5/9", "1+1", "$50 500 мест", "с 10 до 19".
    [GeneratedRegex(PhonePattern + @"|(?<![\d.,$€])\d{1,4}(?:[-–]\d{1,4}){2,}(?!\d)|(?<!\d)\d{1,3}(?:[\p{Zs}.,'’]\d{3}(?!\d)){7,}"
        + @"|(?<![\d.,]|[$€]\p{Zs}?(?:\d{1,2}\p{Zs})?|[$€][\d.,]+m?\p{Zs}?[-–—−]\p{Zs}?(?=[\d.,]+m(?![\p{L}\d²])))"
        + @"(?>\d+(?:[.,]\d+)?(?:/\d+(?:[.,]\d+)?){0,5})\p{Zs}?(?:" + AreaPattern + "|%|процент|foiz|фоиз)"
        + @"|(?:[№#]\p{Zs}?\d{1,3}|(?<!\d)\d{1,2}[/xх×+]\d{1,2}|(?<=(?<!\p{L}|\d(?:-?\p{L}{1,2})?\p{Zs})(?:этаж|эт\.?|floor)\p{Zs})\d{1,2})(?=\p{Zs}\d{3}(?!\d))"
        + @"|(?<=[$€]\p{Zs}?\d{2,3}\p{Zs})[1-9]\d{2}(?=\p{Zs}" + CountedWordPattern + @"(?!\p{L}))"
        + @"|(?:(?<!\d)\d{1,2}[-–]|(?<!\p{L})(?:[сc]|from)\p{Zs}\d{1,2}\p{Zs}(?:до|to)\p{Zs})\d{1,2}(?=\p{Zs}[1-9]\d{2}(?:\p{Zs}\d{3}(?!\d)|\p{Zs}?(?:[$€](?!\d)|usd|доллар|dollar|" + ConventionalUnitPattern + ")))", PatternOptions)]
    private static partial Regex NotAnAmount();

    [GeneratedRegex(@"^(?:19|20)\d{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex Year();

    // A place's word, or a name: a capitalized word that does not speak of a price.
    [GeneratedRegex(@"(?:(?<place>(?<!\p{L})" + PlaceWordPattern + @"\.?|[№#])|(?<!\p{L})(?:" + RoomWordPattern + "|(?!" + PriceWordPattern
        + @"(?!\p{L}))(?-i:\p{Lu})[\p{L}'’‘ʻʼ`]*(?:-\d{1,2})?))[\p{Zs}\-–]*$", PatternOptions | RegexOptions.RightToLeft)]
    private static partial Regex Label();

    [GeneratedRegex(@"^\d{1,3}$", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceNumber();

    [GeneratedRegex(@"^\d{4}$", RegexOptions.CultureInvariant)]
    private static partial Regex PlainThousands();

    [GeneratedRegex(@"^\d{1,2}(?:[.,]\d{1,2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex ShortNumber();

    [GeneratedRegex(@"[.,]\d{1,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex Fraction();

    [GeneratedRegex(@"^[1-9]\d{0,2}[.,]\d{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex OneGroup();

    [GeneratedRegex(@"[\p{Zs}'’]", RegexOptions.CultureInvariant)]
    private static partial Regex GroupMark();

    [GeneratedRegex("[.,]", RegexOptions.CultureInvariant)]
    private static partial Regex Separator();
}
