using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Holds the error texts of the post search.</summary>
public static class PostSearchErrorTexts
{
    /// <summary>Holds the text for a date filter whose fields repeat.</summary>
    public static readonly ErrorText DateFilterRepeated = ScfdErrorText.Of("search.date_filter_repeated",
        en: "Send one date filter with one value per field.",
        ru: "Передайте один фильтр по дате, в каждом поле — одно значение.",
        uz: "Bitta sana filtrini yuboring: har bir maydonida bittadan qiymat bo'lishi kerak.");

    /// <summary>Holds the text for a new search that asks for a later page.</summary>
    public static readonly ErrorText NewSearchPageToken = ScfdErrorText.Of("search.page_token_not_first",
        en: "A new search starts at page token {ComparisonValue}. Later pages require a search ID.",
        ru: "Новый поиск начинается со страницы {ComparisonValue}. Для следующих страниц нужен идентификатор поиска.",
        uz: "Yangi qidiruv {ComparisonValue}-sahifadan boshlanadi. Keyingi sahifalar uchun qidiruv identifikatori kerak.");

    /// <summary>Holds the text for a search text with a character no text holds.</summary>
    public static readonly ErrorText TextUnreadable = ScfdErrorText.Of("search.text_unreadable",
        en: "Remove the invalid characters from the search text.",
        ru: "Уберите из текста поиска недопустимые символы.",
        uz: "Qidiruv matnidan ruxsat etilmagan belgilarni olib tashlang.");

    /// <summary>Holds the text for an answer asked of a search that is not an AI one.</summary>
    public static readonly ErrorText AnswersNeedAiMode = ScfdErrorText.Of("search.answers_need_ai_mode",
        en: "Answers require AI mode.",
        ru: "Ответы доступны только в режиме ИИ.",
        uz: "Javoblar faqat AI rejimida beriladi.");

    /// <summary>Holds the text for an unknown post kind.</summary>
    public static readonly ErrorText KindInvalid = ScfdErrorText.Of("search.kind_invalid",
        en: "The post kind is invalid.",
        ru: "Такого типа публикации нет.",
        uz: "Bunday post turi yo'q.");

    /// <summary>Holds the text for a source or publisher filter with an empty ID or no list.</summary>
    public static readonly ErrorText FilterIdsInvalid = ScfdErrorText.Of("search.filter_ids_invalid",
        en: "Source and publisher filters must contain valid IDs.",
        ru: "В фильтрах по источникам и издателям нужны корректные идентификаторы.",
        uz: "Manba va noshir filtrlarida to'g'ri identifikatorlar bo'lishi kerak.");

    /// <summary>Holds the text for a source or publisher that a search both includes and excludes.</summary>
    public static readonly ErrorText FilterContradicts = ScfdErrorText.Of("search.filter_contradicts",
        en: "A source or content publisher cannot be both included and excluded.",
        ru: "Источник или издатель не может быть одновременно включён и исключён.",
        uz: "Manba yoki noshirni bir vaqtda ham qo'shib, ham chiqarib tashlab bo'lmaydi.");

    /// <summary>Holds the text for a listing search over event dates.</summary>
    public static readonly ErrorText ListingEventDate = ScfdErrorText.Of("search.listing_event_date",
        en: "Use a post or collection date range.",
        ru: "Выберите период по дате публикации или дате сбора.",
        uz: "Joylangan yoki yig'ilgan sana bo'yicha davrni tanlang.");

    /// <summary>Holds the text for a date filter without a known date field.</summary>
    public static readonly ErrorText DateTypeUnknown = ScfdErrorText.Of("search.date_type_unknown",
        en: "Choose postDate, collectedDate or eventDate for dateFilter.type.",
        ru: "Укажите в dateFilter.type значение postDate, collectedDate или eventDate.",
        uz: "dateFilter.type uchun postDate, collectedDate yoki eventDate ni tanlang.");

    /// <summary>Holds the text for a date range without a bound.</summary>
    public static readonly ErrorText DateRangeEmpty = ScfdErrorText.Of("search.date_range_empty",
        en: "A date range needs a start or end.",
        ru: "Укажите начало или конец периода.",
        uz: "Davrning boshini yoki oxirini kiriting.");

    /// <summary>Holds the text for a date range that ends before it starts.</summary>
    public static readonly ErrorText DateRangeReversed = ScfdErrorText.Of("search.date_range_reversed",
        en: "A date range must be in chronological order.",
        ru: "Конец периода не может быть раньше его начала.",
        uz: "Davrning oxiri boshidan oldin bo'lishi mumkin emas.");

    /// <summary>Holds the text for a saved page read with inputs of a new search.</summary>
    public static readonly ErrorText SavedPageTakesNoFilters = ScfdErrorText.Of("search.saved_page_takes_no_filters",
        en: "Read a saved search with its search ID, page token and optional page size.",
        ru: "Для сохранённого поиска передайте только его идентификатор, номер страницы и, если нужно, размер страницы.",
        uz: "Saqlangan qidiruv uchun faqat uning identifikatori, sahifa raqami va kerak bo'lsa sahifa hajmini yuboring.");

    /// <summary>Holds the text for a search ID that names no saved search this request can read.</summary>
    public static readonly ErrorText SavedSearchUnavailable = ScfdErrorText.Of("search.saved_search_unavailable",
        en: "The search ID is invalid or expired for this scope.",
        ru: "Идентификатор поиска здесь не подходит или уже устарел.",
        uz: "Qidiruv identifikatori bu yerga mos emas yoki eskirgan.");

    /// <summary>Holds the text for an AI search on a host that runs none.</summary>
    public static readonly ErrorText AiNotConfigured = ScfdErrorText.Of("search.ai_not_configured",
        en: "AI search is not configured.",
        ru: "ИИ-поиск не настроен.",
        uz: "AI qidiruv sozlanmagan.");

    /// <summary>Holds the text for an AI search with no budget left.</summary>
    public static readonly ErrorText BudgetExhausted = ScfdErrorText.Of("search.budget_exhausted",
        en: "The model budget is exhausted.",
        ru: "Бюджет на модель исчерпан.",
        uz: "Model budjeti tugagan.");

    /// <summary>Holds the text for a ranking the model did not score whole.</summary>
    public static readonly ErrorText ScoresInvalid = ScfdErrorText.Of("search.scores_invalid",
        en: "The model did not return valid scores for every search batch.",
        ru: "Модель вернула верные оценки не для всех частей поиска.",
        uz: "Model qidiruvning hamma qismlari uchun to'g'ri baho qaytarmadi.");

    /// <summary>Holds the text for an answer the model did not ground in the posts.</summary>
    public static readonly ErrorText AnswerInvalid = ScfdErrorText.Of("search.answer_invalid",
        en: "The model returned no valid grounded answer.",
        ru: "Модель не дала ответа, подтверждённого найденными публикациями.",
        uz: "Model topilgan postlarga asoslangan javob bermadi.");
}
