using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Extracts only stated values; missing precision, currency and language stay unknown.</summary>
internal static partial class ExtractionRules
{
    /// <summary>Matches a conventional unit (<c>у.е.</c>, <c>y.e.</c>), which local ads use for US dollars.</summary>
    internal const string ConventionalUnitPattern = @"(?:[уy]\.\s?[еe]\.?|уе)";

    /// <summary>Matches a word that scales the number before it, in Russian, Uzbek or English.</summary>
    internal const string ScaleWordPattern =
        @"(?:тыс(?:яч(?:а|и)?)?|млрд|млн|миллиард(?:а|ов)?|миллион(?:а|ов)?|ming|минг|milliard|million|mlrd|mln|thousand|billion)";

    // Thousands groups may use a space, a dot, a comma or an apostrophe; the whole number must be read, never its tail.
    private const string AmountPattern =
        @"(?:0[.,]\d{1,3}|(?:[1-9]\d{0,2}(?:[\p{Zs}.,'’]\d{3})+|\d+)(?:[.,]\d{1,2})?)(?!\d|[.,'’]\d)";
    // A Cyrillic "к" is also a preposition ("$20 к оплате"), so it scales only when it touches the number.
    private const string ScalePattern = @"(?:(?:\p{Zs}*(?<scale>" + ScaleWordPattern + @"|k)|(?<scale>к))(?!\p{L})\.?)?";
    private const string HighPattern = @"(?:\p{Zs}*(?:[-–—−]|до|to|dan|дан)\p{Zs}*(?<high>" + AmountPattern
        + @")(?:(?:\p{Zs}*(?<highScale>" + ScaleWordPattern + @"|k)|(?<highScale>к))(?!\p{L})\.?)?)?";

    internal static PostDate? Date(string? raw, DateRoleType role)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var value = raw.Trim();
        var iso = IsoDate().Match(value);

        if (!iso.Success || iso.Length != value.Length) return null;

        var year = int.Parse(iso.Groups["year"].Value, CultureInfo.InvariantCulture);

        if (year is < 1 or > 9999) return null;

        var precision = DatePrecisionLevel.Year;
        if (iso.Groups["month"].Success)
        {
            var month = int.Parse(iso.Groups["month"].Value, CultureInfo.InvariantCulture);

            if (month is < 1 or > 12) return null;

            precision = DatePrecisionLevel.Month;
            if (iso.Groups["day"].Success)
            {
                var day = int.Parse(iso.Groups["day"].Value, CultureInfo.InvariantCulture);

                if (day < 1 || day > DateTime.DaysInMonth(year, month)) return null;

                precision = DatePrecisionLevel.Day;
            }
        }
        if (iso.Groups["hour"].Success)
        {
            if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _)) return null;

            precision = iso.Groups["second"].Success ? DatePrecisionLevel.Second
                : iso.Groups["minute"].Success ? DatePrecisionLevel.Minute : DatePrecisionLevel.Hour;
        }

        return new PostDate { RoleType = role, Value = value, PrecisionLevel = precision, Raw = raw };
    }

    internal static IReadOnlyList<PostDate> Dates(string text)
    {
        var dates = new List<PostDate>();
        foreach (Match match in TextDate().Matches(text))
        {
            if (Date(match.Value, DateRoleType.Mentioned) is { } date) dates.Add(date);
        }
        foreach (Match match in EuropeanDate().Matches(text))
        {
            var iso = $"{match.Groups["year"].Value}-{match.Groups["month"].Value}-{match.Groups["day"].Value}";
            if (Date(iso, DateRoleType.Mentioned) is { } date) dates.Add(date with { Raw = match.Value });
        }

        return dates.DistinctBy(date => date.Value).ToList();
    }

    /// <summary>Reads the prices a free text mentions; none of them is known to be the asking price.</summary>
    /// <remarks>Described in <c>packages/Module/Extraction/extraction.md</c> § Text prices.</remarks>
    internal static IReadOnlyList<PostPrice> Prices(string text)
    {
        var result = new List<PostPrice>();
        foreach (Match match in Price().Matches(text))
            if (TextPrice(match) is { } price)
                result.Add(price);
        if (Free().IsMatch(text))
            result.Add(new PostPrice { Free = true, Raw = Free().Match(text).Value, RoleType = PriceRoleType.Mentioned });

        return result;
    }

    /// <summary>Returns the multiplier of a lowercase scale word (<c>тыс</c>, <c>mln</c>); 1 for none.</summary>
    internal static decimal ScaleOf(string word) => word switch
    {
        "" => 1m,
        "milliard" or "mlrd" or "billion" or "миллиард" or "миллиарда" or "миллиардов" or "млрд" => 1_000_000_000m,
        "million" or "mln" or "миллион" or "миллиона" or "миллионов" or "млн" => 1_000_000m,
        _ => 1_000m,
    };

    private static PostPrice? TextPrice(Match match)
    {
        Group low = match.Groups["amount"], high = match.Groups["high"], lead = match.Groups["lead"];
        string scale = match.Groups["scale"].Value, highScale = match.Groups["highScale"].Value, leadScale = match.Groups["leadScale"].Value;
        var stated = new PostPrice
        {
            Currency = match.Groups["usd"].Success ? "USD" : match.Groups["eur"].Success ? "EUR" : "UZS",
            Raw = match.Value, RoleType = PriceRoleType.Mentioned,
        };

        if (high.Success)
        {
            if (Scaled(high.Value, highScale) is not { } max) return null;

            // "5-7 млн": the scale word belongs to both bounds.
            return !lead.Success && Scaled(low.Value, scale.Length > 0 ? scale : highScale) is { } min && IsRange(low.Value, min, high.Value, max)
                ? stated with { Min = min, Max = max }
                : stated with { Amount = max, Raw = match.Value[(high.Index - match.Index)..] };
        }

        if (Scaled(low.Value, scale) is not { } amount) return null;
        if (!lead.Success) return stated with { Amount = amount };

        // "1 млн 500 тыс": the millions lead the thousands of the same amount.
        return amount < 1_000m || amount >= ScaleOf(leadScale.ToLowerInvariant())
            ? stated with { Amount = amount, Raw = match.Value[(low.Index - match.Index)..] }
            : Scaled(lead.Value, leadScale) is { } leading ? stated with { Amount = leading + amount } : null;
    }

    /// <summary>Whether two joined numbers bound one price; a year or a house number before a price does not.</summary>
    private static bool IsRange(string low, decimal min, string high, decimal max) =>
        min > 0 && min < max && min * 100m >= max && (!Year().IsMatch(low) || PlainThousands().IsMatch(high));

    /// <summary>Reads an amount as people write it, times its scale word; null when the number is unclear.</summary>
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
            CultureInfo.InvariantCulture, out decimal amount) ? amount * ScaleOf(scale.ToLowerInvariant()) : null;
    }

    internal static bool IsAmount(string? raw, out decimal amount)
    {
        amount = 0;

        if (raw is null) return false;

        var value = raw.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("\u00a0", string.Empty, StringComparison.Ordinal);
        if (value.Contains(',') && !value.Contains('.'))
        {
            var fraction = value.Length - value.LastIndexOf(',') - 1;
            value = fraction is 1 or 2 ? value.Replace(',', '.') : value.Replace(",", string.Empty, StringComparison.Ordinal);
        }
        else if (value.Contains(',') && value.Contains('.')) value = value.Replace(",", string.Empty, StringComparison.Ordinal);

        return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount) && amount >= 0;
    }

    internal static IReadOnlyList<PostContact> Contacts(string text, bool uzbekContentSource)
    {
        var contacts = new List<PostContact>();
        foreach (Match match in Phone().Matches(text))
        {
            var raw = match.Value.Trim();
            string international = match.Groups["international"].Value;
            var digits = new string(raw.Where(char.IsAsciiDigit).ToArray());
            if (international == "00") digits = digits[2..];
            else if (international.Length == 0 && digits.Length == 9 && uzbekContentSource && UzbekLocal().IsMatch(digits)) digits = "998" + digits;
            else if (international.Length == 0 && !(digits.Length == 12 && digits.StartsWith("998", StringComparison.Ordinal))) continue;
            if (digits.Length is >= 8 and <= 15 && digits[0] != '0')
                contacts.Add(new PostContact { Type = ContactType.Phone, Value = "+" + digits, Raw = raw });
        }
        contacts.AddRange(Email().Matches(text).Cast<Match>().Select(match => new PostContact
        { Type = ContactType.Email, Value = match.Value.ToLowerInvariant(), Raw = match.Value }));
        return contacts.DistinctBy(contact => (contact.Type, contact.Value)).ToList();
    }

    internal static PostLanguage Language(string text, string? locale)
    {
        var cyrl = text.Count(character => character is >= '\u0400' and <= '\u052f');
        var latn = text.Count(character => char.IsAsciiLetter(character));
        var explicitCode = locale?.Split('-', '_')[0].ToLowerInvariant();

        if (explicitCode is "uz" or "ru" or "en")
            return new() { Code = explicitCode, Script = cyrl > latn ? "Cyrl" : "Latn", Confidence = 1, IsMixed = cyrl > 5 && latn > 5 };

        var normalized = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();

        if (normalized.IndexOfAny(['ў', 'қ', 'ғ', 'ҳ']) >= 0 || UzbekWords().IsMatch(normalized))
            return new() { Code = "uz", Script = cyrl > latn ? "Cyrl" : "Latn", Confidence = 0.8, IsMixed = cyrl > 5 && latn > 5 };
        if (cyrl > 0 && cyrl > latn)
            return new() { Code = "ru", Script = "Cyrl", Confidence = 0.6, IsMixed = latn > 5 };
        if (EnglishWords().Matches(normalized).Count >= 2)
            return new() { Code = "en", Script = "Latn", Confidence = 0.6, IsMixed = cyrl > 5 };

        return new() { Code = "und", Script = latn > 0 ? "Latn" : cyrl > 0 ? "Cyrl" : null };
    }

    [GeneratedRegex(@"^(?<year>\d{4})(?:-(?<month>\d{2})(?:-(?<day>\d{2})(?:T(?<hour>\d{2})(?::(?<minute>\d{2})(?::(?<second>\d{2})(?:\.\d+)?)?)?(?:Z|[+-]\d{2}:\d{2})?)?)?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex IsoDate();
    [GeneratedRegex(@"(?<!\d)\d{4}-\d{2}-\d{2}(?:T\d{2}:\d{2}(?::\d{2})?(?:Z|[+-]\d{2}:\d{2})?)?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex TextDate();
    [GeneratedRegex(@"(?<!\d)(?<day>\d{2})\.(?<month>\d{2})\.(?<year>\d{4})(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex EuropeanDate();
    [GeneratedRegex(@"(?<![\d+]|\d[.,:'’\-–—−]|\d{3}[\p{Zs}\-]\d{2}[\p{Zs}\-]|[мm](?=2\p{Zs}))"
        + @"(?:(?<lead>\d{1,3}(?:[.,]\d{1,2})?)\p{Zs}*(?<leadScale>млн|млрд|миллион(?:а|ов)?|миллиард(?:а|ов)?|mln|mlrd|million|milliard)\.?\p{Zs}+)?"
        + "(?<amount>" + AmountPattern + ")" + ScalePattern + HighPattern + @"\p{Zs}*"
        + @"(?:(?:uzs|so['‘’ʻʼ`]?m(?:gacha|ning|dan|lik|ga|da|ni)?|сўм(?:гача|нинг|дан|лик|га|да|ни)?|сум(?:ов|а|ы)?"
        + "|(?<usd>usd|доллар(?:ов|а|ы)?|dollars?|" + ConventionalUnitPattern + @")|(?<eur>eur|euros?|евро))(?!\p{L})|(?:(?<usd>\$)|(?<eur>€))(?!\d))"
        + @"|(?:(?<usd>\$)|(?<eur>€))\p{Zs}?(?<amount>" + AmountPattern + ")" + ScalePattern + HighPattern,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Price();
    [GeneratedRegex(@"^(?:19|20)\d{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex Year();
    [GeneratedRegex(@"^\d{4}$", RegexOptions.CultureInvariant)]
    private static partial Regex PlainThousands();
    [GeneratedRegex(@"^[1-9]\d{0,2}[.,]\d{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex OneGroup();
    [GeneratedRegex(@"[\p{Zs}'’]", RegexOptions.CultureInvariant)]
    private static partial Regex GroupMark();
    [GeneratedRegex("[.,]", RegexOptions.CultureInvariant)]
    private static partial Regex Separator();
    [GeneratedRegex(@"\b(?:free|bepul|бесплатно)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Free();
    [GeneratedRegex(@"(?<![\w\d])(?:\(\p{Zs}*)?(?<international>\+|00)?\d[\d\p{Zs}()\-\u2010-\u2015\u2212]{6,}\d(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex Phone();
    [GeneratedRegex(@"^(?:20|33|50|55|61|62|65|66|67|69|70|71|72|73|74|75|76|77|78|79|88|90|91|93|94|95|97|98|99)\d{7}$", RegexOptions.CultureInvariant)]
    private static partial Regex UzbekLocal();
    [GeneratedRegex(@"\b[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Email();
    [GeneratedRegex(@"\b(?:uchun|bilan|tadbir|narxi|toshkent|bo['‘’ʻ`]ladi|ko['‘’ʻ`]rgazma)\b", RegexOptions.CultureInvariant)]
    private static partial Regex UzbekWords();
    [GeneratedRegex(@"\b(?:the|and|with|from|event|tickets|this|will)\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnglishWords();
}
