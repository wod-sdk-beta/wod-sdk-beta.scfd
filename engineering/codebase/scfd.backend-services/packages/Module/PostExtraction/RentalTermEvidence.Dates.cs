using System.Globalization;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Checks a quote for the date it is said to state.</summary>
/// <remarks>Described in <c>engineering/development/extraction.md</c> § Evidence.</remarks>
internal static partial class RentalTermEvidence
{
    // Month names take Uzbek case suffixes (dekabrda, декабрга) and Russian endings (декабря).
    private const string MonthLatinSuffixPattern = "(?:igacha|gacha|idagi|dagi|idan|dan|ning|iga|ga|ida|da|ni|lik|si|gi|i)?";
    private const string MonthCyrillicSuffixPattern = "(?:игача|гача|идаги|даги|идан|дан|нинг|ига|га|ида|да|ни|лик|си|ги|ь|я|е|ю|й|а|у|ем|ом|и)?";
    private const string DaySuffixPattern = @"(?:\s?-?\s?(?:го|ого|е|ое|й|му|th|st|nd|rd|inchi|nchi|chi|инчи|нчи|чи)(?!\p{L}))?";
    // A day or a date may carry its weekday: "12 (суббота) декабря".
    private const string WeekdayPattern = @"(?:\s?\([^()0-9]{1,20}\))?";
    private const string DayPattern = "(?<day>[0-9]{1,2})(?![0-9])" + DaySuffixPattern + WeekdayPattern;
    private const string AfterDayPattern = "(?<day>[0-9]{1,2})(?![0-9]|[.:][0-9])" + DaySuffixPattern;
    // Each blank has one place to go: a second one would double the ways to read every joined number.
    private const string DayJoinPattern = @"(?:\.?\s*[-–—−]\s*(?:,\s*)?|\s*[,&]\s*(?:(?:и|va|ва|and)\s+)?|\s*(?:-\s*)?(?:и|va|ва|hamda|and|to|до|по|dan|дан)\s*)";
    private const string MonthStemPattern = "(?:jan|yan|feb|fev|mar|apr|may|jun|iyun|jul|iyul|aug|avg|sep|sen|oct|okt|nov|noy|dec|dek|янв|фев|мар|апр|ма[йяею]|июн|июл|авг|сен|окт|ноя|дек)";
    private const string GradeWordPattern = @"(?:этаж(?:е|а|и|ей|ный|ного)?|эт|floors?|qavat\p{L}*|қават\p{L}*|рейтинг\p{L}*|reyting\p{L}*|rating|оценк[аи]|балл\p{L}*|score|верси[яи]|version|площадь|участок)";
    private const string YearWordPattern = @"\s?-?\s?(?:yil\p{L}*|йил\p{L}*|г(?:\.|ода?|оду)?)(?!\p{L})";

    /// <summary>Whether <paramref name="quote"/> states the date <paramref name="value"/> at its precision.</summary>
    internal static bool HasStatedDate(
        string quote,
        string value,
        DatePrecisionLevel precision)
    {
        if (value.Length < 4 || !int.TryParse(value.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out int year))
            return false;

        int? month = value.Length >= 7 && int.TryParse(value.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int parsedMonth)
            ? parsedMonth : null;
        int? day = value.Length >= 10 && int.TryParse(value.AsSpan(8, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int parsedDay)
            ? parsedDay : null;

        string text = DateText(quote);
        var dates = StatedDates(text);
        var numbers = QuoteNumber().Matches(text).Select(number => NumberOf(number.Value));

        if (precision == DatePrecisionLevel.Year)
            return numbers.Contains(year) || dates.Any(date => date.Year == year);

        var named = dates.Where(date => date.Month == month && (date.Year ?? year) == year).ToList();

        if (precision == DatePrecisionLevel.Month)
            return named.Count > 0;
        if (day is not { } stated)
            return false;

        // With no date in the quote its bare numbers are the only days it can name.
        if (dates.Count == 0)
            return numbers.Contains(stated);
        if (named.Any(date => date.Days.Contains(stated)))
            return true;

        // A month alone backs any day but the number the quote gives something else: "Dec 12 artists".
        return named.Count > 0 && dates.All(date => date.Days.Length == 0)
            && (numbers.Contains(stated) || QuoteNumber().Matches(quote).All(number => NumberOf(number.Value) != stated));
    }

    /// <summary>Returns the quote without the numbers that name no date: phones, money, times, places, counts.</summary>
    private static string DateText(string quote)
    {
        // Only the raw quote shows a name's capital letter and tells "may" from "May".
        string text = PhoneNumber().Replace(Normalize(VerbMay().Replace(NamedPlace().Replace(quote, DayOrHouse), " ")), " ");
        char[] rest = text.ToCharArray();
        foreach (TextAmount money in TextAmountReader.Read(text))
            if (money.Currency is not null)
                Array.Fill(rest, ' ', money.Index, money.Length);

        return ShortGaps(NotADate().Replace(ShortGaps(new string(rest)), " "));
    }

    /// <summary>Keeps the number after a name when the next one is the day after it; drops a house number.</summary>
    private static string DayOrHouse(Match place)
    {
        return NumberOf(place.Value) + 1 == NumberOf(place.Groups["next"].Value) ? place.Value : " ";
    }

    private static List<StatedDate> StatedDates(string text)
    {
        List<StatedDate> dates = [.. NumericDate().Matches(text).Select(NumericDateOf).OfType<StatedDate>(), .. NamedDates(text)];
        dates.Sort((first, second) => first.Index.CompareTo(second.Index));

        // A joined pair states its year once: "31 декабря - 2 января 2027".
        for (int index = dates.Count - 2; index >= 0; index--)
            if (dates[index].Year is null && dates[index + 1].Year is { } next && IsJoined(text, dates[index], dates[index + 1]))
                dates[index] = dates[index] with { Year = dates[index].Month > dates[index + 1].Month ? next - 1 : next };
        for (int index = 1; index < dates.Count; index++)
            if (dates[index].Year is null && dates[index - 1].Year is { } previous && IsJoined(text, dates[index - 1], dates[index]))
                dates[index] = dates[index] with { Year = dates[index].Month < dates[index - 1].Month ? previous + 1 : previous };

        return dates;
    }

    private static bool IsJoined(
        string text,
        StatedDate first,
        StatedDate second)
    {
        return first.End <= second.Index && DateJoin().IsMatch(text[first.End..second.Index]);
    }

    private static StatedDate? NumericDateOf(Match date)
    {
        int month = NumberOf(date.Groups["month"].Value);
        int[] days = LastRun(date.Groups["day"]);

        // "12/25/2026" puts the month first.
        if (month > 12 && days is [<= 12])
            (month, days) = (days[0], [month]);
        if (month is < 1 or > 12 || days.Any(day => day is < 1 or > 31))
            return null;

        return new StatedDate(month, days, YearOf(date), date.Index, date.Index + date.Length);
    }

    /// <summary>Reads each month name with the days and the year beside it.</summary>
    private static IEnumerable<StatedDate> NamedDates(string text)
    {
        MatchCollection names = MonthName().Matches(text);
        int read = 0;
        for (int index = 0; index < names.Count; index++)
        {
            Match name = names[index];
            int start = name.Index, end = name.Index + name.Length, next = index + 1 < names.Count ? names[index + 1].Index : text.Length;
            Match before = BeforeMonth().Match(text[read..start]);
            int[] days = LastRun(before.Groups["day"]);

            if (before.Success)
                start = read + before.Index;
            if (days.Length == 0)
                (days, end) = DaysAfter(name, text[end..next], end, isLast: next == text.Length);

            Match after = YearAfterDate().Match(text[end..next]);
            end += after.Length;
            read = end;
            yield return new StatedDate(MonthOf(name), days, YearOf(before) ?? YearOf(after), start, end);
        }
    }

    /// <summary>Reads the days after a month name ("Dec 5", "dekabrning 5-kuni"), unless they count something.</summary>
    private static (int[] Days, int End) DaysAfter(
        Match name,
        string rest,
        int offset,
        bool isLast)
    {
        Match list = AfterMonth().Match(rest);

        // Only English puts the day here by rule; "в декабре 3 показа" counts shows.
        bool isDay = list.Groups["called"].Success || EnglishMonth().IsMatch(name.Value)
            || (list.Groups["closed"].Success && !LocativeMonth().IsMatch(name.Value));

        if (!list.Success || !isDay)
            return ([], offset);

        var days = list.Groups["day"].Captures.ToList();

        // "Dec 28 - 3 Jan": the last day belongs to the next month name.
        if (!isLast && days.Count > 1 && string.IsNullOrWhiteSpace(rest[(days[^1].Index + days[^1].Length)..]))
            days.RemoveAt(days.Count - 1);

        return ([.. days.Select(day => NumberOf(day.Value))], offset + days[^1].Index + days[^1].Length);
    }

    /// <summary>Returns the last days that only grow: "с 10 до 18, 5 декабря" names the 5th alone.</summary>
    private static int[] LastRun(Group group)
    {
        int[] days = [.. group.Captures.OrderBy(day => day.Index).Select(day => NumberOf(day.Value))];
        int first = days.Length - 1;
        while (first > 0 && days[first - 1] < days[first])
            first--;

        return first > 0 ? days[first..] : days;
    }

    private static int? YearOf(Match date)
    {
        return date.Groups["year"] is not { Success: true, Value: var year } ? null
            : NumberOf(year) + (year.Length == 2 ? 2000 : 0);
    }

    private static int MonthOf(Match name)
    {
        return Enumerable.Range(1, 12)
            .First(month => name.Groups["m" + month.ToString(CultureInfo.InvariantCulture)].Success);
    }

    private static int NumberOf(string digits)
    {
        return int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
    }

    /// <summary>Represents one month a quote names, with the days and the year beside it.</summary>
    private readonly record struct StatedDate(
        int Month,
        int[] Days,
        int? Year,
        int Index,
        int End);

    [GeneratedRegex("(?<![0-9])[0-9]{1,4}(?![0-9])", PatternOptions)]
    private static partial Regex QuoteNumber();

    [GeneratedRegex(TextAmountReader.PhonePattern, PatternOptions)]
    private static partial Regex PhoneNumber();

    // "Навои 12, 15 декабря": of two numbers parted by a comma, the one after a name is a house or the day before.
    [GeneratedRegex(@"(?<=(?<![\p{L}'’‘ʻʼ`])(?!(?i:" + MonthStemPattern + @"\p{L}*|со?|во?|на|по|до|от|on|from|базар|bazar|бозор|bozor|(?:дат|числ|дн|sana|сана|kun|кун|пон|вторн|сред|четв|пятн|субб|воскр|mon|tue|wed|thu|fri|sat|sun"
        + @"|показ|концерт|спектакл|сеанс|выставк|ярмарк|мероприят|show|concert|konsert|ko['’‘ʻʼ`]?rgazma|yarmarka|tadbir)\p{L}*)(?!\p{L}))\p{Lu}[\p{L}'’‘ʻʼ`]{2,30}\s)[0-9]{1,3}"
        + @"(?=,\s?(?<next>[0-9]{1,2})(?:\s?[-–—−]\s?[0-9]{1,2})?(?:(?:\s?-?\s?(?:го|е|th|st|nd|rd))?[\s-]{0,2}(?i:" + MonthStemPattern + @")|[./][0-9]{1,2}(?![0-9])))", PatternOptions)]
    private static partial Regex NamedPlace();

    // "You may bring 2 guests", but "See you May 5".
    [GeneratedRegex(@"(?<=(?<!\p{L})(?i:(?<!see\s)you|i|we|they|he|she|it|who|guests|visitors|participants)\s)may(?:\s[0-9]{1,2}(?![0-9]))?(?!\p{L})"
        + @"|(?<!\p{L})may(?=\s(?:be|not|also|have|still|only)(?!\p{L}))", PatternOptions)]
    private static partial Regex VerbMay();

    // Clock times, thousands, percents, floors, ratings, places and counts name no day.
    [GeneratedRegex(@"(?<![0-9])(?:[0-9]{1,2}:[0-9]{2}(?::[0-9]{2})?(?![0-9])|[0-9]{1,3}(?:[\s.,][0-9]{3})+(?![0-9])|[0-9]+(?:[.,][0-9]+)?\s*(?:"
        + CurrencyOrUnitPattern + "|" + TextAmountReader.ScaleWordPattern + @"|%|час(?:а|ов)?|[ap]\.?m)(?!\p{L}))"
        + @"|(?<![0-9.])[0-9]{1,2}(?:\.(?:00|1[3-9]|[2-5][0-9])|-00)(?!\.?[0-9])"
        + @"|(?<!\p{L})(?:(?:в|at)\s+[0-9]{1,2}\.[0-9]{2}|(?:soat|соат)\s+[0-9]{1,2}(?:\.[0-9]{2})?)(?!\.?[0-9])"
        + @"|(?<![0-9./])24\s?/\s?7(?![0-9./])"
        + @"|(?<!\p{L})" + GradeWordPattern + @"\.?\s?[:-]?\s?[0-9]+(?:[./][0-9]{1,2}){0,2}(?![0-9]|[./][0-9]|[\s-]{0,2}" + MonthStemPattern + ")"
        + @"|(?<![0-9./])[0-9]{1,4}(?:[./][0-9]{1,2})?\s?(?:-?\s?(?:й|м|ом|ем|ый|ий|ой)\s)?(?:" + GradeWordPattern + "|соток|сотки|" + TextAmountReader.CountedWordPattern + @")(?!\p{L})"
        + @"|(?<!\p{L})(?:(?:" + TextAmountReader.PlaceWordPattern + "|" + TextAmountReader.RoomWordPattern + @")\.?\s?№?\s?|at\s)[0-9]{1,4}(?:[а-д](?!\p{L}))?(?![0-9]|[./:][0-9]|(?:\s?(?:[-–—−&/]|(?:и|va|ва|and|to|до|по)\s)\s?[0-9]{1,2}){0,3}[\s-]{0,2}(?:(?:го|е|th|st|nd|rd)\s)?(?:of\s)?" + MonthStemPattern + ")", PatternOptions)]
    private static partial Regex NotADate();

    // An ISO date, days and a month joined by dots or slashes, or a month and a year; from the right a list is tried once.
    [GeneratedRegex(@"(?<![0-9./№])(?:(?<year>[0-9]{4})[-./](?<month>[0-9]{2})(?:[-./](?<day>[0-9]{2}))?|" + DayPattern + "(?:" + DayJoinPattern + DayPattern
        + @")*[./](?<month>[0-9]{1,2})(?:[./](?<year>[0-9]{4}|[0-9]{2}))?|(?<month>[0-9]{1,2})[./](?<year>(?:19|20)[0-9]{2})"
        + "|(?<day>[0-9]{1,2})-(?<month>[0-9]{1,2})-(?<year>[0-9]{4}))(?![0-9])", PatternOptions | RegexOptions.RightToLeft)]
    private static partial Regex NumericDate();

    [GeneratedRegex("(?<![0-9№])(?:(?:(?<year>(?:19|20)[0-9]{2})" + YearWordPattern + @"[\s,]*)?" + DayPattern + "(?:(?:" + DayJoinPattern + @"|\s*/\s*)" + DayPattern
        + @")*[\s\-]*(?:of\s+)?|(?<year>(?:19|20)[0-9]{2})" + YearWordPattern + @"[\s,]*)$", PatternOptions | RegexOptions.RightToLeft)]
    private static partial Regex BeforeMonth();

    // A day after a comma counts only when no word follows it: "December 5, 12 artists".
    [GeneratedRegex(@"^[.,]?\s*(?:(?:oyi|ойи)\p{L}*\s+|the\s+)?" + AfterDayPattern + @"(?:\s*(?:[-–—−&/]|and|to|till|until|through|и|va|ва|до|по)\s*" + AfterDayPattern
        + @"|\s*,\s*(?:and\s+)?" + AfterDayPattern + @"(?!\s*(?!and\b)\p{L}))*(?:(?<called>(?=\s*-?\s*(?:kun|кун|sana|сана|числ)))|(?<closed>(?=\s*(?:$|[^\p{L}\s\-]))))?", PatternOptions)]
    private static partial Regex AfterMonth();

    [GeneratedRegex("^" + WeekdayPattern + @"(?:\s*,?\s*(?<year>(?:19|20)[0-9]{2})(?![0-9])(?:" + YearWordPattern + ")?)?", PatternOptions)]
    private static partial Regex YearAfterDate();

    [GeneratedRegex(@"^\s*(?:[-–—−,&/]|и|va|ва|hamda|and|to|till|until|through|до|по|на|dan|дан)?\s*$", PatternOptions)]
    private static partial Regex DateJoin();

    [GeneratedRegex("^(?:jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)$", PatternOptions)]
    private static partial Regex EnglishMonth();

    [GeneratedRegex("(?:е|da|да|dagi|даги)$", PatternOptions)]
    private static partial Regex LocativeMonth();

    [GeneratedRegex(@"(?<!\p{L})(?:"
        + @"(?<m1>yanvar" + MonthLatinSuffixPattern + "|yanv|january|jan|январ" + MonthCyrillicSuffixPattern + "|янв)"
        + @"|(?<m2>fevral" + MonthLatinSuffixPattern + "|fev|february|feb|феврал" + MonthCyrillicSuffixPattern + "|фев)"
        + @"|(?<m3>mart" + MonthLatinSuffixPattern + "|march|mar|март" + MonthCyrillicSuffixPattern + "|мар)"
        + @"|(?<m4>aprel" + MonthLatinSuffixPattern + "|april|apr|апрел" + MonthCyrillicSuffixPattern + "|апр)"
        + @"|(?<m5>may" + MonthLatinSuffixPattern + "|май" + MonthCyrillicSuffixPattern + "|мая|мае|маю)"
        + @"|(?<m6>iyun" + MonthLatinSuffixPattern + "|june|jun|июн" + MonthCyrillicSuffixPattern + ")"
        + @"|(?<m7>iyul" + MonthLatinSuffixPattern + "|july|jul|июл" + MonthCyrillicSuffixPattern + ")"
        + @"|(?<m8>avgust" + MonthLatinSuffixPattern + "|avg|august|aug|август" + MonthCyrillicSuffixPattern + "|авг)"
        + @"|(?<m9>sent(?:y)?abr" + MonthLatinSuffixPattern + "|september|sept|sep|сент(?:я)?бр" + MonthCyrillicSuffixPattern + "|сент|сен)"
        + @"|(?<m10>okt(?:y)?abr" + MonthLatinSuffixPattern + "|okt|october|oct|окт(?:я)?бр" + MonthCyrillicSuffixPattern + "|окт)"
        + @"|(?<m11>noyabr" + MonthLatinSuffixPattern + "|noy|november|nov|ноябр" + MonthCyrillicSuffixPattern + "|ноя)"
        + @"|(?<m12>dekabr" + MonthLatinSuffixPattern + "|dek|december|dec|декабр" + MonthCyrillicSuffixPattern + "|дек)"
        + @")(?!\p{L})", PatternOptions)]
    private static partial Regex MonthName();
}
