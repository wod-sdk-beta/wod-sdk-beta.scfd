using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Etagi;

/// <summary>Holds why the Etagi reader refuses a page.</summary>
internal static class EtagiTexts
{
    /// <summary>Holds the text for a page without its state.</summary>
    internal static readonly ErrorText StateMissing = ScfdErrorText.Of("etagi_pages.state_missing",
        en: "The Etagi page carries no readable page state.",
        ru: "На странице Etagi нет читаемых встроенных данных.",
        uz: "Etagi sahifasida o'qiladigan ichki ma'lumotlar yo'q.");

    /// <summary>Holds the text for an ad of another kind.</summary>
    internal static readonly ErrorText AdOtherKind = ScfdErrorText.Of("etagi_pages.ad_other_kind",
        en: "The Etagi ad is not a Tashkent apartment in the catalog's deal type.",
        ru: "Объявление Etagi — не квартира в Ташкенте с типом сделки этого каталога.",
        uz: "Etagi e'loni katalogdagi bitim turiga oid Toshkent kvartirasi emas.");
}
