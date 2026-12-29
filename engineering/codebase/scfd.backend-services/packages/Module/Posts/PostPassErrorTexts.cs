using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Holds the texts of the errors the AI passes over posts return.</summary>
internal static class PostPassErrorTexts
{
    /// <summary>Holds the text for a host without the shared AI runner.</summary>
    internal static readonly ErrorText AiRunnerMissing = ScfdErrorText.Of("processing.ai_runner_missing",
        en: "The shared AI runner is not composed in this host.",
        ru: "На этом сервере не подключён общий сервис ИИ.",
        uz: "Bu serverda umumiy AI xizmati ulanmagan.");

    /// <summary>Holds the text for a post a pass cannot take: unknown, merged or purged.</summary>
    internal static readonly ErrorText PostNotCurrent = ScfdErrorText.Of("posts.not_current",
        en: "Post not found, or merged or purged.",
        ru: "Публикация не найдена, объединена с другой или удалена.",
        uz: "Post topilmadi, boshqasiga birlashtirilgan yoki o'chirilgan.");

    /// <summary>Holds the text for a post of a source that refuses model processing.</summary>
    internal static readonly ErrorText ModelProcessingOff = ScfdErrorText.Of("posts.model_processing_off",
        en: "A source supplying the post's title or text has model processing off.",
        ru: "У источника, давшего заголовок или текст публикации, выключена обработка моделью.",
        uz: "Post sarlavhasi yoki matnini bergan manbada modelda qayta ishlash o'chirilgan.");

    /// <summary>Holds the text for a post without a title or text to tag.</summary>
    internal static readonly ErrorText NothingToTag = ScfdErrorText.Of("posts.nothing_to_tag",
        en: "The post has no title or text to tag.",
        ru: "У публикации нет ни заголовка, ни текста, по которым можно проставить теги.",
        uz: "Postda teg qo'yish uchun sarlavha ham, matn ham yo'q.");

    /// <summary>Holds the text for a post without a title or text to extract.</summary>
    internal static readonly ErrorText NothingToExtract = ScfdErrorText.Of("posts.nothing_to_extract",
        en: "The post has no title or text to extract.",
        ru: "У публикации нет ни заголовка, ни текста, из которых можно извлечь данные.",
        uz: "Postda ma'lumot ajratish uchun sarlavha ham, matn ham yo'q.");

    /// <summary>Holds the text for an extraction of a post whose current content has no tags.</summary>
    internal static readonly ErrorText NotTagged = ScfdErrorText.Of("posts.not_tagged",
        en: "Tag the post first: its current title and text have no done post-tags answer.",
        ru: "Сначала проставьте публикации теги: для её текущих заголовка и текста готового ответа post-tags нет.",
        uz: "Avval postga teg qo'ying: joriy sarlavhasi va matni uchun tayyor post-tags javobi yo'q.");

    /// <summary>Holds the text for an extraction of a post tagged as neither an event nor a listing.</summary>
    internal static readonly ErrorText NotEventOrListing = ScfdErrorText.Of("posts.not_event_or_listing",
        en: "The post's tags name neither an event nor a listing.",
        ru: "По тегам публикация — не мероприятие и не объявление.",
        uz: "Teglarga ko'ra, bu post tadbir ham, e'lon ham emas.");

    /// <summary>Holds the text for a backfill in a host that cannot extract.</summary>
    internal static readonly ErrorText ExtractionUnavailable = ScfdErrorText.Of("processing.extraction_unavailable",
        en: "Extraction needs the shared AI runner and a demand source in this host.",
        ru: "Чтобы извлекать данные, на этом сервере нужны общий сервис ИИ и список того, что извлекать.",
        uz: "Ma'lumot ajratish uchun bu serverda umumiy AI xizmati va ajratiladigan ma'lumotlar ro'yxati kerak.");

    /// <summary>Holds the text for a report whose window has not started.</summary>
    internal static readonly ErrorText ReportStartsLate = ScfdErrorText.Of("posts.report_starts_late",
        en: "The report must start before now.",
        ru: "Начало отчёта должно быть в прошлом.",
        uz: "Hisobotning boshi o'tmishda bo'lishi kerak.");
}
