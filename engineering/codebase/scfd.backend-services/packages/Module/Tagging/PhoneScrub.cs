using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Replaces phone numbers in a post's words with <c>[phone]</c> before any prompt renders them.</summary>
/// <remarks>Described in <c>engineering/development/post-tags.md</c> § Phone scrub.</remarks>
internal static partial class PhoneScrub
{
    /// <summary>The text a phone number becomes.</summary>
    internal const string Placeholder = "[phone]";

    private const int MinRunDigits = 9;
    private const int MaxRunDigits = 12;
    private const int MinPlusDigits = 7;
    private const int MaxPlusDigits = 15;
    private const int UzbekDigits = 12;
    private const int CueWindow = 24;
    private const int QuantityWindow = 16;

    /// <summary>Returns <paramref name="text"/> with phone numbers replaced by <see cref="Placeholder"/>.</summary>
    /// <param name="text">The post's title or text, or another line a prompt receives.</param>
    internal static string? Apply(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        string plus = Plus().Replace(text, ScrubPlus);
        return Run().Replace(plus, match => ScrubRun(match, plus));
    }

    private static string ScrubPlus(Match match)
    {
        var (core, tail) = TrimTail(match.Value);
        if (Digits(core) > UzbekDigits && DigitsOf(core).StartsWith("998", StringComparison.Ordinal))
        {
            core = CutDigits(core, UzbekDigits);
            tail = match.Value[core.Length..];
        }

        return Digits(core) is >= MinPlusDigits and <= MaxPlusDigits ? Placeholder + tail : match.Value;
    }

    private static string ScrubRun(Match match, string input)
    {
        string value = match.Value;
        var (core, tail) = TrimTail(value);
        if (Digits(core) > MaxRunDigits && DigitsOf(core).StartsWith("998", StringComparison.Ordinal))
        {
            core = CutDigits(core, UzbekDigits);
            tail = value[core.Length..];
        }

        return IsPhone(core, input, match.Index, match.Index + core.Length) ? Placeholder + tail : value;
    }

    private static bool IsPhone(
        string run,
        string input,
        int index,
        int end)
    {
        int digits = Digits(run);

        if (digits is < MinRunDigits or > MaxRunDigits)
            return false;
        if (IsAfterCue(input, index))
            return true;
        if (HasFollowingQuantity(input, end))
            return false;

        string[] groups = Groups(run);

        if (groups.Length == 1)
            return IsBarePhone(groups[0]);
        if (IsThousandGrouped(run) && !IsUzbekMobile(DigitsOf(run)))
            return false;

        return !DateLike().IsMatch(run) && !groups.All(group => group.Length == 4)
            && groups[^1].Length >= 2 && groups[0].Length <= 4 && groups.Length <= 6;
    }

    /// <summary>Whether the digits are a 9-digit Uzbek mobile or city number that is not a round price.</summary>
    private static bool IsUzbekMobile(string digits)
    {
        return digits.Length == 9 && OperatorCode().IsMatch(digits) && !PriceLike().IsMatch(digits);
    }

    private static bool IsBarePhone(string digits)
    {
        return digits.Length switch
        {
            9 => IsUzbekMobile(digits),
            11 => digits[0] is '7' or '8' && !PriceLike().IsMatch(digits),
            12 => digits.StartsWith("998", StringComparison.Ordinal),
            _ => false,
        };
    }

    private static bool IsAfterCue(string input, int index)
    {
        int start = Math.Max(0, index - CueWindow);
        return Cue().IsMatch(input.AsSpan(start, index - start));
    }

    /// <summary>Whether a currency or unit word or symbol follows within 3 characters of the number.</summary>
    private static bool HasFollowingQuantity(string input, int end)
    {
        return Quantity().IsMatch(input.AsSpan(end, Math.Min(QuantityWindow, input.Length - end)));
    }

    private static bool IsThousandGrouped(string value)
    {
        return ThousandShape().IsMatch(value.Replace("(", "").Replace(")", "").Trim());
    }

    /// <summary>Splits off lone trailing digits (<c>90 123 45 67 2</c>) while 9 digits or more remain.</summary>
    private static (string Core, string Tail) TrimTail(string value)
    {
        string core = value;
        while (Digits(core) > MinRunDigits && TailGroup().Match(core) is { Success: true } tail && tail.Groups["d"].Length == 1)
            core = core[..tail.Index];

        return (core, value[core.Length..]);
    }

    private static string CutDigits(string value, int digits)
    {
        int seen = 0;
        for (int index = 0; index < value.Length; index++)
            if (char.IsAsciiDigit(value[index]) && ++seen == digits)
                return value[..(index + 1)];

        return value;
    }

    private static string[] Groups(string value)
    {
        return NonDigits().Split(value).Where(group => group.Length > 0).ToArray();
    }

    private static string DigitsOf(string value)
    {
        return new(value.Where(char.IsAsciiDigit).ToArray());
    }

    private static int Digits(string value)
    {
        return value.Count(char.IsAsciiDigit);
    }

    [GeneratedRegex(@"(?<![\w+])\+[ \t ]*\(?\d[\d \t \-.()]{5,20}\d", RegexOptions.CultureInvariant)]
    private static partial Regex Plus();

    // A digit run with at most two separators between digits, never glued to a longer number, plus-number or decimal.
    [GeneratedRegex(@"(?<![\d+])(?<![\d][.,])\(?\d(?:[ \t  \-.()]{0,2}\d){6,15}(?![\d]|[.,]\d)", RegexOptions.CultureInvariant)]
    private static partial Regex Run();

    [GeneratedRegex(@"[ \t  \-.()]*(?<d>\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex TailGroup();

    [GeneratedRegex(@"^\d{1,3}(?:[   .,]\d{3})+$", RegexOptions.CultureInvariant)]
    private static partial Regex ThousandShape();

    [GeneratedRegex(@"^(?:\d{1,2}[./\-]\d{1,2}[./\-](?:\d{4}|\d{2})|(?:19|20)\d{2}-(?:0[1-9]|1[0-2])-(?:0[1-9]|[12]\d|3[01]))(?!\d)",
        RegexOptions.CultureInvariant)]
    private static partial Regex DateLike();

    [GeneratedRegex(@"\D+", RegexOptions.CultureInvariant)]
    private static partial Regex NonDigits();

    // The first two digits of an Uzbek mobile or city number.
    [GeneratedRegex(@"^(?:20|33|50|55|6[125679]|7[0-9]|88|9[013-5789])\d{7}$", RegexOptions.CultureInvariant)]
    private static partial Regex OperatorCode();

    // A currency or unit word or symbol after a number, within 3 separator characters.
    [GeneratedRegex(@"^[ \t\u00a0.,:/\-]{0,3}(?:(?:сум|сўм|so['’‘ʻʼ`]?m|sum|uzs|usd|долл|dollar|eur)\p{L}*|(?:у\.?\s?е|y\.?\s?e)(?!\p{L})|\$|€|[мm]\s?[2²]|(?:кв|kv|sqm)(?:\.|(?!\p{L})))",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Quantity();

    [GeneratedRegex(@"^\d{1,3}0{6,}$", RegexOptions.CultureInvariant)]
    private static partial Regex PriceLike();

    [GeneratedRegex(@"(?:тел|tel|phone|call|whats|watsap|vatsap|viber|telegram|телеграм|звон|связ|aloqa|номер|nomer|контакт|contact|\bwa|\bws)\p{L}*[\s:.\-–—()]*$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Cue();
}
