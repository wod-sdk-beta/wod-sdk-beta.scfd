using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the texts of the engine's own refusals.</summary>
internal static class EngineErrorTexts
{
    /// <summary>Holds the text for a capture processor that is not registered.</summary>
    internal static readonly ErrorText ProcessorMissing = ScfdErrorText.Of("capture_processors.unavailable",
        en: "The capture processor is unavailable.",
        ru: "Обработчик снимков недоступен.",
        uz: "Nusxani qayta ishlovchi mavjud emas.");

    /// <summary>Holds the text for a processor that cannot serve the source.</summary>
    internal static readonly ErrorText ProcessorUnsupported = ScfdErrorText.Of("capture_processors.source_unsupported",
        en: "This processor does not support the selected source.",
        ru: "Этот обработчик не поддерживает выбранный источник.",
        uz: "Bu qayta ishlovchi tanlangan manbani qo'llab-quvvatlamaydi.");

    /// <summary>Holds the text for a source without model processing.</summary>
    internal static readonly ErrorText ModelProcessingOff = ScfdErrorText.Of("content_sources.model_processing_off",
        en: "Model processing is disabled for this source.",
        ru: "Для этого источника обработка моделью выключена.",
        uz: "Bu manba uchun modelda qayta ishlash o'chirilgan.");

    /// <summary>Holds the text for a source whose model processing starts by hand.</summary>
    internal static readonly ErrorText ModelProcessingManual = ScfdErrorText.Of("content_sources.model_processing_manual",
        en: "Model processing is manual for this source: start the Post Content Processing stage by hand.",
        ru: "Для этого источника обработка моделью запускается вручную: запустите этап «Обработка содержимого» сами.",
        uz: "Bu manba uchun modelda qayta ishlash qo'lda boshlanadi: «Mazmunni qayta ishlash» bosqichini o'zingiz ishga tushiring.");

    /// <summary>Holds the text for a host the engine never planned work for.</summary>
    internal static readonly ErrorText HostUnknown = ScfdErrorText.Of("hosts.not_found",
        en: "No host '{host}': the engine has planned no work for it.",
        ru: "Хоста «{host}» нет: для него не планировалось заданий.",
        uz: "«{host}» xosti yo'q: u uchun ish rejalashtirilmagan.");

    /// <summary>Holds the text for a lane the host does not have.</summary>
    internal static readonly ErrorText LaneUnknown = ScfdErrorText.Of("hosts.lane_not_found",
        en: "Host '{host}' has no lane '{lane}'.",
        ru: "У хоста «{host}» нет очереди «{lane}».",
        uz: "«{host}» xostida «{lane}» navbati yo'q.");

    /// <summary>Holds the text for a failure count outside its bounds.</summary>
    internal static readonly ErrorText AutoOffCountOutOfRange = ScfdErrorText.Of("pipelines.auto_off_count_out_of_range",
        en: "The count must be between {From} and {To}.",
        ru: "Число неудачных запусков должно быть от {From} до {To}.",
        uz: "Muvaffaqiyatsiz ishga tushirishlar soni {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a stage write without a stage.</summary>
    internal static readonly ErrorText StageMissing = ScfdErrorText.Of("pipelines.stage_required",
        en: "Select a stage and provide its settings.",
        ru: "Выберите этап и укажите его настройки.",
        uz: "Bosqichni tanlang va uning sozlamalarini kiriting.");

    /// <summary>Holds the text for a pipeline without a discovery catalog.</summary>
    internal static readonly ErrorText CatalogMissing = ScfdErrorText.Of("pipelines.catalog_missing",
        en: "This pipeline has no published discovery catalog.",
        ru: "Для этого конвейера у источника нет каталога, в котором искать публикации.",
        uz: "Bu konveyer uchun manbada post qidiriladigan katalog yo'q.");

    /// <summary>Holds the text for a cursor of another list or none at all.</summary>
    internal static readonly ErrorText DiscoveryCursorInvalid = ScfdErrorText.Of("discoveries.cursor_invalid",
        en: "The cursor is malformed or belongs to another section's list: pass the previous page's next value.",
        ru: "Курсор повреждён или относится к списку другого раздела: передайте значение next с предыдущей страницы.",
        uz: "Kursor buzilgan yoki boshqa bo'lim ro'yxatiga tegishli: oldingi sahifadagi next qiymatini yuboring.");
}
