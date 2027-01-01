using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Checks AI answers' quotes against the text the model read: verbatim, on whole tokens.</summary>
internal static partial class RentalTermEvidence
{
    private const RegexOptions PatternOptions = RegexOptions.CultureInvariant;
    private const int MaxConnection = 300;
    // Seven groups hold any amount; an open repeat would read a long chain again from each of its numbers.
    private const string NumberPattern = @"[+-]?(?:[0-9]{1,3}(?:\s[0-9]{3}){1,6}|[0-9]+)(?:[.,][0-9]+)?";
    private const string WrittenNumberPattern = @"(?:один|одна|одну|одного|одной|месячной|два|две|двух|три|тр[её]х|bir|birta|бир|ikki|икки|uch|уч|yarim|ярим|one|two|three|half)";
    private const string TimeUnitPattern = @"(?:ноч(?:ь|и|ей)|сут(?:ки|ок)|день|дня|дней|недел[яиюь]|месяц(?:а|ев)?|год(?:а|ов)?|лет|(?:tun|kun|hafta|oy|yil)(?:ga)?|(?:тун|кун|ҳафта|ой|йил)(?:га)?|nights?|days?|weeks?|months?|years?)";
    private const string ExplicitCurrencyPattern = @"(?:usd|доллар(?:ов|а)?|uzs|сум(?:ов|а)?|сўм|so'm|eur|евро|rub|kzt|[$€₽₸])";
    // Conventional units (у.е., y.e., уе) are USD for Layer 2 only; rental-terms@2 keeps its pinned rule.
    private const string CurrencyOrUnitPattern = @"(?:" + ExplicitCurrencyPattern + "|" + TextAmountReader.ConventionalUnitPattern + ")";
    private const string UtilityWordPattern = @"(?:комм?унал[а-я]*|квартплат[а-я]*|komm?unal\w*|kamunal\w*)";
    // The Uzbek words for the price that may stand before "is in it" or "is not": narxga, ijara haqiga, narx ichiga.
    private const string UzbekPricePattern = @"(?:(?:ijara|ижара|arenda|аренда)\s+)?(?:(?:narx|нарх)\w*\s+(?:(?:ichiga|ичига)\s+)?|(?:haqq?iga|ҳаққ?ига)\s+)?";
    private const string UzbekEntersPattern = @"(?:kiradi|киради|kirmaydi|кирмайди|kiritilgan|киритилган|ichida|ичида)";
    private const string UtilityServicePattern = @"(?:electricity|power|gas|water|internet|wi-?fi|heating|(?:tele)?phone|cable|tv|garbage|trash"
        + @"|свет(?:а|у|ом)?|электр\w*|газ(?:а|у|ом|ни|га)?|вод(?:а|ы|у|ой|е)|водоснабжени[а-я]*|интернет\w*|вай-?фай|отоплени[а-я]*"
        + @"|телефон\w*|домофон\w*|лифт\w*|мусор\w*|тв|телевидени[а-я]*"
        + @"|elektr\w*|svet\w*|tok(?:ni|ga)?|chiroq\w*|gaz(?:ni|ga)?|suv(?:ni|ga)?|isitish\w*|issiqlik\w*|telefon\w*|lift\w*|chiqindi\w*|musor\w*"
        + @"|ток(?:ни|га)?|чироқ\w*|сув(?:ни|га)?|иситиш\w*|иссиқлик\w*|чиқинди\w*)";

    internal static (RentalTermsAnswer? Answer, string? Reason) Parse(
        string? output,
        string description,
        int visibleLength)
    {
        if (string.IsNullOrWhiteSpace(output))
            return (null, RentalTermEvidenceTexts.AnswerEmpty.ToText());

        RentalTermsAnswer? answer;

        try
        {
            answer = JsonSerializer.Deserialize<RentalTermsAnswer>(output, EvidenceWire.ReadOptions);
        }
        catch (JsonException)
        {
            return (null, RentalTermEvidenceTexts.AnswerInvalid.ToText());
        }

        if (answer is null)
            return (null, RentalTermEvidenceTexts.AnswerInvalid.ToText());
        if (!VerifyDeposit(answer.Deposit, description, visibleLength, conventionalUnits: false))
            return (null, RentalTermEvidenceTexts.DepositUnmatched.ToText());
        if (!VerifyMinimumStay(answer.MinimumStay, description, visibleLength))
            return (null, RentalTermEvidenceTexts.MinimumStayUnmatched.ToText());
        if (!VerifyAdvanceRent(answer.AdvanceRent, description, visibleLength, conventionalUnits: false))
            return (null, RentalTermEvidenceTexts.AdvanceRentUnmatched.ToText());
        if (!VerifyUtilities(answer.Utilities, description, visibleLength))
            return (null, RentalTermEvidenceTexts.UtilitiesUnmatched.ToText());

        return (answer, null);
    }

    /// <summary>Checks each term of <paramref name="answer"/> on its own; a failing term becomes unknown.</summary>
    /// <param name="answer">The model's terms.</param>
    /// <param name="description">The text the quotes must come from.</param>
    /// <param name="visibleLength">How much of <paramref name="description"/> the model read.</param>
    internal static (RentalTermsAnswer Answer, IReadOnlyList<string> Rejected) CheckTerms(
        RentalTermsAnswer answer,
        string description,
        int visibleLength)
    {
        var rejected = new List<string>();
        var deposit = Keep(answer.Deposit, VerifyDeposit(answer.Deposit, description, visibleLength, conventionalUnits: true), "deposit", rejected);
        var minimum = Keep(answer.MinimumStay, VerifyMinimumStay(answer.MinimumStay, description, visibleLength), "minimumStay", rejected);
        var advance = Keep(answer.AdvanceRent, VerifyAdvanceRent(answer.AdvanceRent, description, visibleLength, conventionalUnits: true), "advanceRent", rejected);
        var utilities = Keep(answer.Utilities, VerifyUtilities(answer.Utilities, description, visibleLength), "utilities", rejected);
        return (new RentalTermsAnswer(deposit, minimum, advance, utilities), rejected);
    }

    /// <summary>Whether <paramref name="evidence"/> is a verbatim, whole-token quote of the visible text.</summary>
    internal static bool IsQuoted(
        string? evidence,
        string text,
        int visibleLength)
    {
        if (string.IsNullOrWhiteSpace(evidence) || evidence.Length > text.Length)
            return false;

        int offset = text.IndexOf(evidence, 0, Math.Min(visibleLength, text.Length), StringComparison.Ordinal);
        return offset >= 0 && HasWholeTokens(text, offset, evidence.Length);
    }

    /// <summary>Whether <paramref name="quote"/> states <paramref name="amount"/>, scale words included.</summary>
    internal static bool HasStatedAmount(string quote, decimal amount)
    {
        return TextAmountReader.Read(quote).Any(stated => stated.Value == amount || stated.Max == amount);
    }

    private static RentalTerm<T> Keep<T>(
        RentalTerm<T>? term,
        bool verified,
        string field,
        List<string> rejected) where T : class
    {
        if (verified && term is not null)
            return term;

        rejected.Add(field);
        return RentalTerm<T>.Unknown;
    }

    private static bool VerifyDeposit(
        RentalTerm<RentalDeposit>? term,
        string description,
        int visibleLength,
        bool conventionalUnits)
    {
        return Verify(term, description, visibleLength, DepositCue(), (value, quote, cue) => IsDeposit(value, quote, cue, conventionalUnits));
    }

    private static bool VerifyMinimumStay(
        RentalTerm<RentalDuration>? term,
        string description,
        int visibleLength)
    {
        return Verify(term, description, visibleLength, MinimumCue(), IsDuration);
    }

    private static bool VerifyAdvanceRent(
        RentalTerm<RentalAdvance>? term,
        string description,
        int visibleLength,
        bool conventionalUnits)
    {
        return Verify(term, description, visibleLength, AdvanceCue(), (value, quote, cue) => IsAdvance(value, quote, cue, conventionalUnits));
    }

    private static bool VerifyUtilities(
        RentalTerm<RentalUtilities>? term,
        string description,
        int visibleLength)
    {
        return Verify(term, description, visibleLength, UtilitiesCue(), IsUtilities, ambiguousExclusion: true);
    }

    private static bool Verify<T>(
        RentalTerm<T>? term,
        string description,
        int visibleLength,
        Regex cue,
        Func<T, string, Regex, bool> agrees,
        bool ambiguousExclusion = false)
        where T : class
    {
        if (term?.Claims is null)
            return false;
        if (term.Status == RentalTermStatus.Unknown)
            return term.Claims.Count == 0;
        if (term.Claims.Count == 0)
            return false;

        var distinctValues = new HashSet<T?>();
        foreach (var claim in term.Claims)
        {
            if (string.IsNullOrWhiteSpace(claim?.Evidence) || !IsQuoted(claim.Evidence, description, visibleLength))
                return false;

            // The quote fits in the model's input. Token and clause checks use the saved description.
            int offset = description.IndexOf(claim.Evidence, 0, Math.Min(visibleLength, description.Length), StringComparison.Ordinal);
            string quote = Normalize(claim.Evidence);

            if (!cue.IsMatch(quote))
                return false;

            string clause = Normalize(Clause(description, offset, claim.Evidence.Length));
            string statement = Normalize(Clause(description, offset, claim.Evidence.Length, stopAtComma: false));

            if (Uncertain().IsMatch(statement) || (claim.Value is null ? !IsNegated(cue, quote, ambiguousExclusion)
                : IsNegated(cue, clause, ambiguousExclusion) || !agrees(claim.Value, quote, cue)
                    || !agrees(claim.Value, ambiguousExclusion ? statement : clause, cue)))
                return false;
            if (!distinctValues.Add(claim.Value))
                return false;
        }

        return term.Status switch
        {
            RentalTermStatus.Present => distinctValues.Count == 1 && !distinctValues.Contains(null),
            RentalTermStatus.Absent => distinctValues.Count == 1 && distinctValues.Contains(null),
            RentalTermStatus.Conflict => distinctValues.Count >= 2,
            _ => false,
        };
    }

    private static bool IsDeposit(
        RentalDeposit value,
        string quote,
        Regex cue,
        bool conventionalUnits)
    {
        return IsPayment(value.Amount, value.Currency, value.RentMultiple, quote, cue, conventionalUnits);
    }

    private static bool IsAdvance(
        RentalAdvance value,
        string quote,
        Regex cue,
        bool conventionalUnits)
    {
        return value.Duration is { } duration
            ? value.Amount is null && value.Currency is null && value.RentMultiple is null && IsDuration(duration, quote, cue)
            : IsPayment(value.Amount, value.Currency, value.RentMultiple, quote, cue, conventionalUnits);
    }

    private static bool IsPayment(
        decimal? amount,
        string? currency,
        decimal? rentMultiple,
        string quote,
        Regex cue,
        bool conventionalUnits)
    {
        var currencyName = conventionalUnits ? CurrencyOrUnitName() : CurrencyName();
        var labels = cue.Matches(quote);

        if (amount is null && currency is null && rentMultiple is null)
            return !Quantity().IsMatch(quote) && !currencyName.IsMatch(quote) && !DurationNumber().IsMatch(quote)
                && !RentMultiple().IsMatch(quote) && RequiredPayment().Matches(quote).Any(requirement => IsConnected(quote, labels, requirement));
        if (rentMultiple is > 0 && amount is null && currency is null)
        {
            var times = RentMultiple().Matches(quote);
            return times.Count == 1 && Quantity().Matches(quote).Count <= 1
                && CountOf(times[0].Groups["count"].Value) == rentMultiple && IsConnected(quote, labels, times[0]);
        }

        if (amount is not > 0 || rentMultiple is not null || DurationNumber().IsMatch(quote))
            return false;

        if (conventionalUnits)
            return TextAmountReader.Read(quote) is [{ Max: null } stated] && stated.Value == amount && stated.Currency == currency
                && (currency is not null || !currencyName.IsMatch(quote)) && IsConnected(quote, labels, stated.Index, stated.Index + stated.Length);

        // rental-terms@2 keeps its own pinned reading of amounts.
        var numbers = Quantity().Matches(quote);
        return numbers.Count == 1 && IsMoneyMatch(quote, labels, numbers[0], currencyName.Matches(quote), amount.Value, currency);
    }

    private static bool IsMoneyMatch(
        string quote,
        MatchCollection labels,
        Match number,
        MatchCollection currencies,
        decimal expected,
        string? currency)
    {
        int end = number.Index + number.Length;
        var scale = MoneyScale().Match(quote[end..]);
        string token = scale.Groups["scale"].Value;
        decimal multiplier = TextAmountReader.ScaleOf(token);
        int scaledEnd = end + scale.Length;

        if (CountOf(number.Value) is not { } count || count <= 0m || count > decimal.MaxValue / multiplier || count * multiplier != expected
            || !IsConnected(quote, labels, number.Index, scaledEnd))
            return false;

        if (currencies.Count == 0)
            return currency is null;
        if (currencies.Count != 1 || CurrencyOf(currencies[0].Value) != currency)
            return false;

        var stated = currencies[0];
        return string.IsNullOrWhiteSpace(Between(quote, number.Index, scaledEnd, stated.Index, stated.Index + stated.Length));
    }

    private static bool IsDuration(
        RentalDuration duration,
        string quote,
        Regex cue)
    {
        var terms = DurationNumber().Matches(quote);
        return duration.Count > 0 && terms.Count == 1 && Quantity().Matches(quote).Count <= 1
            && CountOf(terms[0].Groups["count"].Value) == duration.Count
            && UnitOf(terms[0].Groups["unit"].Value) == duration.UnitType && IsConnected(quote, cue.Matches(quote), terms[0]);
    }

    private static bool IsUtilities(
        RentalUtilities utilities,
        string quote,
        Regex cue)
    {
        if (InclusionOutsideRent().IsMatch(quote))
            return false;

        var labels = cue.Matches(quote);
        bool separate = UtilitySeparate().Matches(quote).Any(value => IsConnected(quote, labels, value));
        bool included = UtilityIncluded().Matches(quote).Any(value => IsConnected(quote, labels, value));
        bool partial = UtilityPartial().IsMatch(quote);
        bool excepted = UtilityServiceException().IsMatch(quote);
        return utilities.BillingType switch
        {
            RentalUtilitiesBillingType.Included => included && !separate && !partial && !excepted && !UtilityException().IsMatch(quote),
            RentalUtilitiesBillingType.Separate => separate && !partial,
            // An excepted service makes an inclusion partial; beside a refusal ("not included, except water") it does not.
            RentalUtilitiesBillingType.Partial => included && (partial || (excepted && !separate)),
            _ => false,
        };
    }

    private static bool IsConnected(
        string quote,
        MatchCollection labels,
        Match value)
    {
        return IsConnected(quote, labels, value.Index, value.Index + value.Length);
    }

    /// <summary>Whether only connecting words stand between a value and a label of its term.</summary>
    private static bool IsConnected(
        string quote,
        MatchCollection labels,
        int start,
        int end)
    {
        // No label is a connecting word, so only the nearest one on each side can name the value.
        int before = -1;
        foreach (Match label in labels)
        {
            if (label.Index >= end)
                return IsConnector(quote, end, label.Index) || (before >= 0 && IsConnector(quote, before, start));
            if (label.Index + label.Length > start)
                return true;

            before = label.Index + label.Length;
        }

        return before >= 0 && IsConnector(quote, before, start);
    }

    private static bool IsConnector(
        string quote,
        int start,
        int end)
    {
        return end - start <= MaxConnection
            && Connector().IsMatch(CurrencyName().Replace(quote[start..end], string.Empty));
    }

    private static string Between(
        string text,
        int firstStart,
        int firstEnd,
        int secondStart,
        int secondEnd)
    {
        int start = Math.Min(firstEnd, secondEnd);
        int end = Math.Max(firstStart, secondStart);
        return start < end ? text[start..end] : string.Empty;
    }

    private static bool HasWholeTokens(
        string text,
        int start,
        int length)
    {
        int end = start + length;
        return (start == 0 || !IsSplittingToken(text, start))
            && (end == text.Length || !IsSplittingToken(text, end));
    }

    private static bool IsSplittingToken(string text, int boundary)
    {
        return IsTokenCharacter(text[boundary - 1]) && IsTokenCharacter(text[boundary])
            || (text[boundary] is '.' or ',' && IsNumericPunctuation(text, boundary))
            || (text[boundary - 1] is '.' or ',' && IsNumericPunctuation(text, boundary - 1));
    }

    private static bool IsTokenCharacter(char character)
    {
        return char.IsLetterOrDigit(character)
            || char.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark;
    }

    private static string Clause(
        string text,
        int start,
        int length,
        bool stopAtComma = true)
    {
        int left = start;
        int right = start + length;
        while (left > 0 && !IsClauseBreak(text, left - 1, stopAtComma))
            left--;
        while (right < text.Length && !IsClauseBreak(text, right, stopAtComma))
            right++;

        return text[left..right];
    }

    private static bool IsClauseBreak(
        string text,
        int index,
        bool stopAtComma)
    {
        return text[index] switch
        {
            '.' => !IsNumericPunctuation(text, index),
            ',' => stopAtComma && !IsNumericPunctuation(text, index),
            ';' or '!' or '?' or '\n' or '\r' => true,
            _ => false,
        };
    }

    private static bool IsNumericPunctuation(string text, int index)
    {
        return index > 0 && index + 1 < text.Length && char.IsAsciiDigit(text[index - 1]) && char.IsAsciiDigit(text[index + 1]);
    }

    private static bool IsNegated(
        Regex cue,
        string text,
        bool ambiguousExclusion)
    {
        foreach (Match occurrence in cue.Matches(text))
        {
            var prefix = AbsenceBefore().Match(text, 0, occurrence.Index);

            if (prefix.Success && (!ambiguousExclusion || prefix.Groups["word"].Value is not ("без" or "without"))
                || AbsenceAfter().IsMatch(text.AsSpan(occurrence.Index + occurrence.Length)))
                return true;
        }

        return false;
    }

    private static string Normalize(string raw)
    {
        return ShortGaps(raw.ToLowerInvariant().Replace('ё', 'е').Replace('’', '\'').Replace('‘', '\'').Replace('ʻ', '\'').Replace('ʼ', '\'').Replace('`', '\''));
    }

    /// <summary>Cuts each run of blanks to two, so the patterns cost no more on a long gap.</summary>
    private static string ShortGaps(string text)
    {
        return LongGap().Replace(text, static gap => gap.ValueSpan.ContainsAny('\r', '\n') ? "\n\n" : "  ");
    }

    private static decimal? CountOf(string raw)
    {
        if (AmbiguousNumberSeparator().IsMatch(raw))
            return null;

        string number = Space().Replace(raw, string.Empty).Replace(',', '.');

        if (decimal.TryParse(number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var parsed))
            return parsed;

        return number switch
        {
            "один" or "одна" or "одну" or "одного" or "одной" or "месячной" or "bir" or "birta" or "бир" or "one" => 1,
            "два" or "две" or "двух" or "ikki" or "икки" or "two" => 2,
            "три" or "трех" or "uch" or "уч" or "three" => 3,
            "yarim" or "ярим" or "half" => 0.5m,
            _ => null,
        };
    }

    private static RentalDurationUnitType? UnitOf(string label)
    {
        return (label.EndsWith("ga", StringComparison.Ordinal)
            || label.EndsWith("га", StringComparison.Ordinal) ? label[..^2] : label) switch
        {
            "ночь" or "ночи" or "ночей" or "tun" or "тун" or "night" or "nights" => RentalDurationUnitType.Night,
            "сутки" or "суток" or "день" or "дня" or "дней" or "kun" or "кун" or "day" or "days" => RentalDurationUnitType.Day,
            "неделя" or "неделю" or "недели" or "недель" or "hafta" or "ҳафта" or "week" or "weeks" => RentalDurationUnitType.Week,
            "месяц" or "месяца" or "месяцев" or "oy" or "ой" or "month" or "months" => RentalDurationUnitType.Month,
            "год" or "года" or "годов" or "лет" or "yil" or "йил" or "year" or "years" => RentalDurationUnitType.Year,
            _ => null,
        };
    }

    private static string CurrencyOf(string token)
    {
        return token switch
        {
            "$" or "usd" or "доллар" or "долларов" or "доллара" => "USD",
            "€" or "eur" or "евро" => "EUR",
            "₽" or "rub" => "RUB",
            "₸" or "kzt" => "KZT",
            _ when ConventionalUnitOnly().IsMatch(token) => "USD",
            _ => "UZS",
        };
    }

    [GeneratedRegex(@"\s+", PatternOptions)]
    private static partial Regex Space();

    [GeneratedRegex(@"\s{3,}", PatternOptions)]
    private static partial Regex LongGap();

    [GeneratedRegex(@"^[\s:=()\-–—]*(?:(?:в\s+(?:размере|сумме|виде)|в\s+цену|за|составля[а-я]*|обязател[а-я]*|аренды|проживания|услуг[а-я]*|платеж[а-я]*|оплачива[а-я]*|частично|часть|of|is|for|included\s+in\s+the\s+price|charges|partially|are|puli|пули|to'lov[а-яa-z]*|тўлов[а-я]*|narxga|нархга|qisman|қисман)(?:[\s:=()\-–—]+|$))*$", PatternOptions)]
    private static partial Regex Connector();

    [GeneratedRegex(@"\b(?:возможно|вероятно|может\s+потребоваться|если|только\s+(?:при|для)|в\s+зависимости\s+от|possibly|if|maybe|only\s+(?:for|when)|depending\s+on|ehtimol|agar|эҳтимол|агар)\b", PatternOptions)]
    private static partial Regex Uncertain();

    [GeneratedRegex(@"\b(?:обязател(?:ен|ьна|ьно|ьны)|требуется|необходим(?:а|о|ы)?|нужен|нужна|required|mandatory|compulsory|must\s+be\s+paid|shart|majburiy|talab\s+qilinadi|шарт|мажбурий|талаб\s+қилинади)\b", PatternOptions)]
    private static partial Regex RequiredPayment();

    [GeneratedRegex(@"(?<![\p{L}\d])" + NumberPattern + @"(?![\d]|[.,]\d)", PatternOptions)]
    private static partial Regex Quantity();

    [GeneratedRegex(@"^[+-]?[1-9][0-9]{0,2}[.,][0-9]{3}$", PatternOptions)]
    private static partial Regex AmbiguousNumberSeparator();

    [GeneratedRegex(@"(?<!\p{L})" + ExplicitCurrencyPattern + @"(?!\p{L})", PatternOptions)]
    private static partial Regex CurrencyName();

    [GeneratedRegex(@"(?<!\p{L})" + CurrencyOrUnitPattern + @"(?!\p{L})", PatternOptions)]
    private static partial Regex CurrencyOrUnitName();

    [GeneratedRegex("^" + TextAmountReader.ConventionalUnitPattern + "$", PatternOptions)]
    private static partial Regex ConventionalUnitOnly();

    [GeneratedRegex(@"^(?:(?<scale>к)|\s*(?:(?<scale>k)|(?<scale>" + TextAmountReader.ScaleWordPattern + @")(?:[-']?" + TextAmountReader.UzbekCaseSuffixPattern + @")?))\b\.?", PatternOptions)]
    private static partial Regex MoneyScale();

    [GeneratedRegex(@"(?<![\p{L}\d])(?<count>" + NumberPattern + "|" + WrittenNumberPattern + @")\s*(?:-\s*)?(?<unit>" + TimeUnitPattern + @")(?!\p{L})", PatternOptions)]
    private static partial Regex DurationNumber();

    [GeneratedRegex(@"(?<![\p{L}\d])(?<count>" + NumberPattern + "|" + WrittenNumberPattern + @")\s*(?:(?:x|×|раз(?:а)?|times)\s*(?:rent|аренд[а-я]*|ijara|ижара)|(?:месяц(?:а|ев)?|месячн[а-я]*)\s+(?:арендной\s+платы|плат[а-я]*|аренд[а-я]*|оплат[а-я]*)|(?:oylik\s+ijara|ойлик\s+ижара|month(?:'s|s')?\s+rent))|(?<count>месячной)\s+(?:арендной\s+платы|аренды|платы|оплаты)", PatternOptions)]
    private static partial Regex RentMultiple();

    [GeneratedRegex(@"\b(?:залог[а-я]*|депозит[а-я]*|depozit\w*|garov\w*|гаров\w*|deposit)\b", PatternOptions)]
    private static partial Regex DepositCue();

    [GeneratedRegex(@"\b(?:минимум|минимальн[а-я]*(?:\s+срок[а-я]*)?|не\s+менее|kamida|minimal\s+muddat|камида|минимал\s+муддат|minimum(?:\s+stay)?|at\s+least|от(?=\s+(?:" + NumberPattern + "|" + WrittenNumberPattern + @")\s+" + TimeUnitPattern + @"\b))\b", PatternOptions)]
    private static partial Regex MinimumCue();

    [GeneratedRegex(@"\b(?:предоплат[а-я]*|аванс[а-я]*|оплат[а-я]*\s+вперед|oldindan\s+(?:to'lov|to'lanadi)|олдиндан\s+(?:тўлов|тўланади)|advance\s+(?:rent|payment)|prepaid\s+rent)\b", PatternOptions)]
    private static partial Regex AdvanceCue();

    [GeneratedRegex(@"\b(?:" + UtilityWordPattern + @"|utility|utilities)\b", PatternOptions)]
    private static partial Regex UtilitiesCue();

    [GeneratedRegex(@"\b(?<word>без|нет|no|without)\s+(?:отдельн[а-я]*\s+)?$", PatternOptions | RegexOptions.RightToLeft)]
    private static partial Regex AbsenceBefore();

    [GeneratedRegex(@"^\s*[:=]?\s*(?:(?:" + NumberPattern + @")\s*(?:" + CurrencyOrUnitPattern + "|" + TimeUnitPattern + @")?\s+)?(?:не\s+(?:нуж[а-я]*|требу[а-я]*|берется|взимается|предусмотр[а-я]*)|нет|отсутств[а-я]*|отмен[а-я]*|yo'q|йўқ|olinmaydi|олинмайди|talab\s+qilinmaydi|талаб\s+қилинмайди|shart\s+emas|шарт\s+эмас|none|not\s+required|waived|0(?:[.,]0+)?)(?![\p{L}\d]|[.,]\d)", PatternOptions)]
    private static partial Regex AbsenceAfter();

    [GeneratedRegex(@"\b(?:не\s+включ[а-я]*|(?:совсем\s+)?отдельно|not\s+included|separately|alohida|алоҳида|kiritilmagan|киритилмаган"
        + "|" + UzbekPricePattern + @"(?:kirmaydi|кирмайди))\b|\+\s*(?:" + UtilityWordPattern + @"|utilities)", PatternOptions)]
    private static partial Regex UtilitySeparate();

    [GeneratedRegex(@"\b(?:включ[а-я]*|вход[а-я]*\s+в\s+(?:цену|стоимость|аренду)|included|kiritilgan|киритилган"
        + "|" + UzbekPricePattern + @"(?:ichida|ичида|kiradi|киради))\b", PatternOptions)]
    private static partial Regex UtilityIncluded();

    [GeneratedRegex(@"\b(?:included\s+(?:in|into)\s+(?!(?:the\s+)?(?:rent|price|(?:monthly|daily)\s+rent|asking\s+price)\b)\p{L}+|включ[а-я]*\s+в\s+(?!(?:(?:общую|месячную|суточную)\s+)?(?:цену|стоимость|аренду|арендную\s+плату)\b)\p{L}+|(?:(?:in|into)\s+(?:the\s+)?(?:deposit|advance(?:\s+rent|\s+payment)?)|в\s+(?:залог[а-я]*|депозит[а-я]*|предоплат[а-я]*))\s+(?:\p{L}+\s+){0,3}(?:включ[а-я]*|included)"
        // Uzbek puts the place first: into the deposit or the advance (depozitga kiradi), or inside it (garov ichida).
        + @"|(?:depozit|garov|zalog|avans|депозит|гаров|залог|аванс|(?:oldindan|олдиндан)\s+(?:to'lov|тўлов))[\p{L}']*"
        + @"(?:\s+(?:puli|пули|summasi|суммаси)[\p{L}']*)?"
        + @"(?:(?<=ga|га)(?:\s+[\p{L}']+){0,3}?\s+" + UzbekEntersPattern + @"|\s+(?:ichiga|ичига|ichida|ичида))"
        // Or into the utilities themselves: internet kommunalga kiradi.
        + "|" + UtilityWordPattern + @"(?:\s+(?:to'lov|тўлов|xizmat|хизмат)[\p{L}']*)?(?<=ga|га)\s+(?:(?:ham|ҳам)\s+)?" + UzbekEntersPattern
        + @")\b", PatternOptions)]
    private static partial Regex InclusionOutsideRent();

    [GeneratedRegex(@"\b(?:except|кроме|за\s+исключением|bundan\s+tashqari|бундан\s+ташқари)\b", PatternOptions)]
    private static partial Regex UtilityException();

    [GeneratedRegex(@"\b(?:except|кроме|lekin|лекин)\s+"
        + @"(?:(?:for|the|only|faqat|фақат|только|платы|оплаты|за|hot|cold|горяч[а-я]*|холодн[а-я]*|issiq|sovuq|иссиқ|совуқ)\s+){0,4}"
        + UtilityServicePattern + @"(?!\p{L})", PatternOptions)]
    private static partial Regex UtilityServiceException();

    [GeneratedRegex(@"\b(?:частично|partially|qisman|қисман)\b", PatternOptions)]
    private static partial Regex UtilityPartial();
}
