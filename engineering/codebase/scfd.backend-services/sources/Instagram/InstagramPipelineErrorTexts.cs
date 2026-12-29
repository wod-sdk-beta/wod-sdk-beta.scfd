using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Holds the error texts of the pipeline settings the Instagram adapter refuses.</summary>
internal static class InstagramPipelineErrorTexts
{
    /// <summary>Holds the text for a scope other than the source's publisher profile.</summary>
    internal static readonly ErrorText ScopeUnsupported = ScfdErrorText.Of("pipelines.instagram_scope_unsupported",
        en: "Instagram pipelines require the content source's public publisher profile URL, without query overrides or path restriction.",
        ru: "Конвейеру Instagram нужен адрес открытого профиля издателя своего источника, без параметров запроса и ограничения по пути.",
        uz: "Instagram konveyeriga manba noshirining ochiq profili manzili kerak, so'rov parametrlarisiz va yo'l cheklovisiz.");

    /// <summary>Holds the text for a page size outside the range.</summary>
    internal static readonly ErrorText PageSizeOutOfRange = ScfdErrorText.Of("pipelines.instagram_page_size_out_of_range",
        en: "Instagram page size must be 1–{max}.",
        ru: "Размер страницы Instagram должен быть от 1 до {max}.",
        uz: "Instagram sahifa hajmi 1 dan {max} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a page limit outside the range.</summary>
    internal static readonly ErrorText PagesOutOfRange = ScfdErrorText.Of("pipelines.instagram_pages_out_of_range",
        en: "The Instagram run page limit must be 1–{max}.",
        ru: "Лимит страниц Instagram за запуск должен быть от 1 до {max}.",
        uz: "Bir ishga tushirishdagi Instagram sahifalari limiti 1 dan {max} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a post limit outside the range.</summary>
    internal static readonly ErrorText ItemsOutOfRange = ScfdErrorText.Of("pipelines.instagram_items_out_of_range",
        en: "Instagram posts per run must be 1–{max}.",
        ru: "Число публикаций Instagram за запуск должно быть от 1 до {max}.",
        uz: "Bir ishga tushirishdagi Instagram postlari soni 1 dan {max} gacha bo'lishi kerak.");
}
