using System.Text;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Reads a text's language from its words.</summary>
/// <remarks>Described in <c>packages/Module/Extraction/extraction.md</c> § Language.</remarks>
internal static partial class ExtractionRules
{
    /// <summary>The known words each of two languages needs for a text to count as mixed.</summary>
    private const int MixedWords = 3;

    /// <summary>The most words one known word speaks for, so that a name in a list carries few others.</summary>
    private const int WordsPerKnownWord = 4;

    private static readonly HashSet<string> UzbekWords = Words("""
        va bilan uchun yoki ham emas faqat bor yangi yaqin yaqinida yonida oldida ichida orqali kerak mumkin mavjud barcha hamma xamma
        boshqa alohida umumiy uy uyda uylar xona xonali xonalar qavat qavati maydon maydoni hovli sotiladi sotuvda sotaman beriladi
        beramiz beraman ijara ijaraga narx narxi narxda haqi xaqi manzil holati tuman tumani shahar oila oilaga qizlar qizlarga
        bollarga talabalarga yaxshi qulay toza arzon tayyor sharoit sharoiti sharoitlar sharoitlari oshxona yuvish mashinasi muzlatkich
        xizmat xizmati kim kir siz bizda hurmatli iltimos javob aloqa qilingan joylashgan yashash muddatga kvartirada kelishiladi
        tadbir tadbiri kirish bepul konsert ishtirok kuni soat yil
        ва билан учун ёки хам эмас факат бор янги якин якинида ёнида олдида ичида оркали керак мумкин мавжуд барча хамма бошка алохида
        умумий уй уйда уйлар хона хонали хоналар кават кавати майдони ховли сотилади сотувда сотаман берилади берамиз бераман ижара
        ижарага нарх нархи нархда манзил холати туман тумани шахар оила оилага кизлар кизларга талабаларга яхши кулай тоза арзон
        тайёр шароит ошхона хизмат хизмати хизматлари ким сиз бизда хурматли мурожаат алока килинган килиб эгаси эгасидан булади мулк
        квартирада келишилади тадбир кириш бепул куни соат йил
        """);

    private static readonly HashSet<string> RussianWords = Words("""
        и в на с по для от не за из до под при без или а но что как это все всё вся есть нет если только также можно очень более мы
        вы наш ваш вам нас продам продаю продается продаётся продажа сдам сдаю сдается сдаётся куплю цена аренду квартиру квартире
        квартир комната комнаты комнат комнатная комнатную площадь рядом новая состояние состоянии срочно звоните пишите имеется
        имеются условия услуги семью семья вход бесплатно
        """);

    private static readonly HashSet<string> EnglishWords = Words("""
        the and with for from of is are this that will you your our we to in at on an it or be have all rent sale apartment rooms
        floor price available located near event events tickets by their they has not can but about more which
        """);

    /// <summary>Reads the language of a text's words; the page's locale decides only when they say nothing.</summary>
    /// <returns>The language, and whether it is the page's own claim.</returns>
    internal static (PostLanguage Language, bool IsFromLocale) Language(string text, string? locale)
    {
        var cyrl = text.Count(IsCyrillic);
        var latn = text.Count(char.IsAsciiLetter);
        var page = locale?.Split('-', '_')[0].ToLowerInvariant();
        var declared = page is "uz" or "ru" or "en" ? page : null;
        var counts = CountWords(text);
        var most = counts.Max(count => count.Words);

        if (most == 0)
        {
            // An English page claims nothing about a text mostly in Cyrillic.
            var isFromLocale = declared is not null && (declared != "en" || latn >= cyrl);
            var guess = isFromLocale ? declared! : cyrl > latn ? "ru" : "und";
            var script = cyrl > latn ? "Cyrl" : latn > 0 ? "Latn" : cyrl > 0 ? "Cyrl" : null;
            return (new() { Code = guess, Script = script, Confidence = guess == "und" ? null : 0.4 }, isFromLocale);
        }

        var leaders = counts.Where(count => count.Words == most).ToList();
        var winner = leaders.FirstOrDefault(count => count.Code == declared, leaders[0]);
        var confidence = leaders.Count > 1 ? 0.5 : winner.Code == declared ? 1 : 0.8;
        bool isMixed = counts.Count(count => count.Known >= MixedWords) > 1;

        return (new() { Code = winner.Code, Script = winner.Script, Confidence = confidence, IsMixed = isMixed }, false);
    }

    /// <summary>Counts the known Uzbek, Russian and English words of a text and estimates each one's words.</summary>
    private static (string Code, string Script, int Known, double Words)[] CountWords(string text)
    {
        var normalized = Apostrophe().Replace(text.Normalize(NormalizationForm.FormC).ToLowerInvariant(), "'");
        var words = Word().Matches(normalized).Select(match => match.Value).ToList();
        bool hasCyrillicWord = words.Any(word => word.Length >= 3 && word.Any(IsCyrillic));
        int cyrillic = 0, uzCyrillic = 0, uzLatin = 0, ru = 0, en = 0;
        var openings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in words)
        {
            if (word.Any(IsCyrillic))
            {
                cyrillic++;
                uzCyrillic += IsUzbek(word) ? 1 : 0;
                ru += IsRussian(word) ? 1 : 0;
            }
            // Beside Cyrillic words a Latin word this short is a name or a code: a VA panel, The North Face.
            else if (!hasCyrillicWord || word.Length > 3)
            {
                uzLatin += IsUzbek(word) ? 1 : 0;
                en += EnglishWords.Contains(word) ? 1 : 0;
                if (IsUzbekOpening(word)) openings.Add(word);
            }
        }

        // One English word alone is as likely a brand's as the ad's own, and one o' or g' an o'clock or an O'Reilly.
        en = en > 1 ? en : 0;
        uzLatin += uzLatin + openings.Count > 1 ? openings.Count : 0;
        var latin = words.Count - cyrillic;
        var (uzCyrillicWords, uzLatinWords) = (Share(cyrillic, uzCyrillic, ru), Share(latin, uzLatin, en));

        return
        [
            ("uz", uzCyrillicWords > uzLatinWords ? "Cyrl" : "Latn", uzCyrillic + uzLatin, uzCyrillicWords + uzLatinWords),
            ("ru", "Cyrl", ru, Share(cyrillic, ru, uzCyrillic)),
            ("en", "Latn", en, Share(latin, en, uzLatin)),
        ];
    }

    // A script's words split between its two languages as their known words do; with none known they are names.
    private static double Share(
        int words,
        int known,
        int others)
    {
        return known == 0 ? 0 : Math.Min((double)words * known / (known + others), known * WordsPerKnownWord);
    }

    // ў қ ғ ҳ and the Latin o' g' are Uzbek letters; an English 's after o or g is not one of them.
    private static bool IsUzbek(string word)
    {
        return UzbekWords.Contains(word) || word.AsSpan().IndexOfAny("ўқғҳ") >= 0
            || (HasUzbekLatinLetter(word.AsSpan(1)) && !word.EndsWith("'s", StringComparison.Ordinal));
    }

    // Known only by the o' or g' it opens with, as an English o'clock or an Irish name is.
    private static bool IsUzbekOpening(string word)
    {
        return HasUzbekLatinLetter(word) && !IsUzbek(word) && !word.EndsWith("'s", StringComparison.Ordinal);
    }

    private static bool HasUzbekLatinLetter(ReadOnlySpan<char> word)
    {
        return word.Contains("o'", StringComparison.Ordinal) || word.Contains("g'", StringComparison.Ordinal);
    }

    // Uzbek Cyrillic has neither ы nor щ.
    private static bool IsRussian(string word)
    {
        return RussianWords.Contains(word) || word.AsSpan().IndexOfAny('ы', 'щ') >= 0;
    }

    private static bool IsCyrillic(char character)
    {
        return character is >= '\u0400' and <= '\u052f';
    }

    private static HashSet<string> Words(string list)
    {
        return new(list.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\p{L}+(?:'\p{L}+)*", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    [GeneratedRegex("[‘’ʻʼ`´]", RegexOptions.CultureInvariant)]
    private static partial Regex Apostrophe();
}
