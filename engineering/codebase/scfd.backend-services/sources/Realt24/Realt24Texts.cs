using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;

/// <summary>Holds why the Realt24 reader refuses a page.</summary>
internal static class Realt24Texts
{
    /// <summary>Holds the text for a page without its state.</summary>
    internal static readonly ErrorText StateMissing = ScfdErrorText.Of("realt24_pages.state_missing",
        en: "The Realt24 page carries no readable __NEXT_DATA__.",
        ru: "На странице Realt24 нет читаемого блока __NEXT_DATA__.",
        uz: "Realt24 sahifasida o'qiladigan __NEXT_DATA__ bloki yo'q.");

    /// <summary>Holds the text for an ad of another kind.</summary>
    internal static readonly ErrorText AdOtherKind = ScfdErrorText.Of("realt24_pages.ad_other_kind",
        en: "The Realt24 ad is not a Tashkent apartment for rent or sale.",
        ru: "Объявление Realt24 — не квартира в Ташкенте под аренду или на продажу.",
        uz: "Realt24 e'loni ijaraga yoki sotuvga qo'yilgan Toshkent kvartirasi emas.");
}
