using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the texts of the rules of a <see cref="SubscriptionSelector"/>.</summary>
public static class SelectorErrorTexts
{
    /// <summary>Holds the text for a subject type that does not exist.</summary>
    public static readonly ErrorText SubjectTypeUnknown = ScfdErrorText.Of("selectors.subject_type_unknown",
        en: "Subject type '{SubjectType}' is not one of {Allowed}.",
        ru: "Неизвестный тип объекта «{SubjectType}»; выберите из: {Allowed}.",
        uz: "«{SubjectType}» degan obyekt turi yo'q; quyidagilardan birini tanlang: {Allowed}.");

    /// <summary>Holds the text for too many domains.</summary>
    public static readonly ErrorText TooManyDomains = ScfdErrorText.Of("selectors.too_many_domains",
        en: "A selector names at most {MaxCount} domains.",
        ru: "Укажите в выборке не больше {MaxCount, plural, one {# категории} few {# категорий} many {# категорий} other {# категории}}.",
        uz: "Tanlamada ko'pi bilan {MaxCount} ta turkum ko'rsating.");

    /// <summary>Holds the text for a domain key of the wrong form.</summary>
    public static readonly ErrorText DomainKeyMalformed = ScfdErrorText.Of("selectors.domain_key_malformed",
        en: "Domain key '{DomainKey}' is not a taxonomy key: lowercase words joined by '-' and '/'.",
        ru: "«{DomainKey}» — не ключ категории: он состоит из слов строчными буквами, соединённых «-» и «/».",
        uz: "«{DomainKey}» turkum kaliti emas: kalit kichik harfli so'zlardan iborat bo'lib, ular «-» va «/» bilan bog'lanadi.");

    /// <summary>Holds the text for too many exceptions of one domain.</summary>
    public static readonly ErrorText TooManyExceptions = ScfdErrorText.Of("selectors.too_many_exceptions",
        en: "Domain '{DomainKey}' names at most {MaxCount} exceptions.",
        ru: "Укажите для категории «{DomainKey}» не больше {MaxCount, plural, one {# исключения} few {# исключений} many {# исключений} other {# исключения}}.",
        uz: "«{DomainKey}» turkumi uchun ko'pi bilan {MaxCount} ta istisno ko'rsating.");

    /// <summary>Holds the text for an exception of the wrong form.</summary>
    public static readonly ErrorText ExceptionMalformed = ScfdErrorText.Of("selectors.exception_malformed",
        en: "Exception '{Except}' is not a taxonomy key: lowercase words joined by '-' and '/'.",
        ru: "Исключение «{Except}» — не ключ категории: он состоит из слов строчными буквами, соединённых «-» и «/».",
        uz: "«{Except}» istisnosi turkum kaliti emas: kalit kichik harfli so'zlardan iborat bo'lib, ular «-» va «/» bilan bog'lanadi.");

    /// <summary>Holds the text for an exception outside its domain.</summary>
    public static readonly ErrorText ExceptionOutsideDomain = ScfdErrorText.Of("selectors.exception_outside_domain",
        en: "Exception '{Except}' is not strictly under domain '{DomainKey}'.",
        ru: "Исключение «{Except}» должно быть подкатегорией «{DomainKey}».",
        uz: "«{Except}» istisnosi «{DomainKey}» turkumining ichki turkumi bo'lishi kerak.");

    /// <summary>Holds the text for too many topics.</summary>
    public static readonly ErrorText TooManyTopics = ScfdErrorText.Of("selectors.too_many_topics",
        en: "A selector names at most {MaxCount} topics.",
        ru: "Укажите в выборке не больше {MaxCount, plural, one {# темы} few {# тем} many {# тем} other {# темы}}.",
        uz: "Tanlamada ko'pi bilan {MaxCount} ta mavzu ko'rsating.");

    /// <summary>Holds the text for too many excluded topics.</summary>
    public static readonly ErrorText TooManyExcludedTopics = ScfdErrorText.Of("selectors.too_many_excluded_topics",
        en: "A selector excludes at most {MaxCount} topics.",
        ru: "Исключите из выборки не больше {MaxCount, plural, one {# темы} few {# тем} many {# тем} other {# темы}}.",
        uz: "Tanlamadan ko'pi bilan {MaxCount} ta mavzuni chiqarib tashlang.");

    /// <summary>Holds the text for a topic of the wrong form, named or excluded.</summary>
    public static readonly ErrorText TopicMalformed = ScfdErrorText.Of("selectors.topic_malformed",
        en: "Topic '{Topic}' is not a lowercase word, or words joined by '-', of at most {MaxLength} characters.",
        ru: "Тема «{Topic}» записана неверно: нужно слово строчными буквами или несколько слов через «-», не длиннее "
            + "{MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        uz: "«{Topic}» mavzusi noto'g'ri yozilgan: kichik harfli so'z yoki «-» bilan bog'langan so'zlar kerak, ko'pi bilan {MaxLength} ta belgi.");

    /// <summary>Holds the text for too many excluded domains.</summary>
    public static readonly ErrorText TooManyExcludedDomains = ScfdErrorText.Of("selectors.too_many_excluded_domains",
        en: "A selector excludes at most {MaxCount} domains.",
        ru: "Исключите из выборки не больше {MaxCount, plural, one {# категории} few {# категорий} many {# категорий} other {# категории}}.",
        uz: "Tanlamadan ko'pi bilan {MaxCount} ta turkumni chiqarib tashlang.");

    /// <summary>Holds the text for an excluded domain key of the wrong form.</summary>
    public static readonly ErrorText ExcludedDomainMalformed = ScfdErrorText.Of("selectors.excluded_domain_malformed",
        en: "Excluded domain key '{DomainKey}' is not a taxonomy key: lowercase words joined by '-' and '/'.",
        ru: "Исключаемая категория «{DomainKey}» — не ключ категории: он состоит из слов строчными буквами, соединённых «-» и «/».",
        uz: "Chiqarib tashlanadigan «{DomainKey}» turkum kaliti emas: kalit kichik harfli so'zlardan iborat bo'lib, ular «-» va «/» bilan bog'lanadi.");

    /// <summary>Holds the text for too many excluded timeframes.</summary>
    public static readonly ErrorText TooManyExcludedTimeframes = ScfdErrorText.Of("selectors.too_many_excluded_timeframes",
        en: "A selector excludes at most {MaxCount} timeframes.",
        ru: "Исключите из выборки не больше {MaxCount, plural, one {# значения времени} few {# значений времени} many {# значений времени} other {# значения времени}}.",
        uz: "Tanlamadan ko'pi bilan {MaxCount} ta vaqt qiymatini chiqarib tashlang.");

    /// <summary>Holds the text for a timeframe that does not exist.</summary>
    public static readonly ErrorText TimeframeUnknown = ScfdErrorText.Of("selectors.timeframe_unknown",
        en: "Timeframe '{Timeframe}' is not one of {Allowed}.",
        ru: "Неизвестное время «{Timeframe}»; выберите из: {Allowed}.",
        uz: "«{Timeframe}» degan vaqt qiymati yo'q; quyidagilardan birini tanlang: {Allowed}.");

    /// <summary>Holds the text for too many refs in the include list.</summary>
    public static readonly ErrorText TooManyIncludedRefs = ScfdErrorText.Of("selectors.too_many_included_refs",
        en: "The include list names at most {MaxCount} source refs.",
        ru: "Укажите в списке источников не больше {MaxCount, plural, one {# записи} few {# записей} many {# записей} other {# записи}}.",
        uz: "Manbalar ro'yxatida ko'pi bilan {MaxCount} ta yozuv ko'rsating.");

    /// <summary>Holds the text for too many refs in the exclude list.</summary>
    public static readonly ErrorText TooManyExcludedRefs = ScfdErrorText.Of("selectors.too_many_excluded_refs",
        en: "The exclude list names at most {MaxCount} source refs.",
        ru: "Укажите в списке исключений не больше {MaxCount, plural, one {# записи} few {# записей} many {# записей} other {# записи}}.",
        uz: "Istisnolar ro'yxatida ko'pi bilan {MaxCount} ta yozuv ko'rsating.");

    /// <summary>Holds the text for a source ref with no id or more than one.</summary>
    public static readonly ErrorText RefTargetCount = ScfdErrorText.Of("selectors.ref_target_count",
        en: "A source ref names exactly one of contentPublisherId, contentSourceId or pipelineId.",
        ru: "В записи об источнике укажите ровно одно из полей: contentPublisherId, contentSourceId или pipelineId.",
        uz: "Manba yozuvida contentPublisherId, contentSourceId yoki pipelineId maydonlaridan faqat bittasini ko'rsating.");

    /// <summary>Holds the text for a context on an excluded source ref.</summary>
    public static readonly ErrorText ExcludedRefContext = ScfdErrorText.Of("selectors.excluded_ref_context",
        en: "An excluded source ref carries no context.",
        ru: "Для исключённого источника контекст не указывают.",
        uz: "Chiqarib tashlangan manba uchun kontekst ko'rsatilmaydi.");

    /// <summary>Holds the text for too many context pairs on one source ref.</summary>
    public static readonly ErrorText TooManyContextPairs = ScfdErrorText.Of("selectors.too_many_context_pairs",
        en: "A source ref's context holds at most {MaxCount} pairs.",
        ru: "Укажите в контексте источника не больше {MaxCount, plural, one {# пары} few {# пар} many {# пар} other {# пары}}.",
        uz: "Manba kontekstida ko'pi bilan {MaxCount} ta juftlik ko'rsating.");

    /// <summary>Holds the text for a blank or overlong context key.</summary>
    public static readonly ErrorText ContextKeyLength = ScfdErrorText.Of("selectors.context_key_length",
        en: "Context key '{ContextKey}' must be 1 to {MaxLength} characters.",
        ru: "Ключ контекста «{ContextKey}» должен быть длиной от 1 до {MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        uz: "«{ContextKey}» kontekst kaliti 1 tadan {MaxLength} tagacha belgidan iborat bo'lishi kerak.");

    /// <summary>Holds the text for a missing or overlong context value.</summary>
    public static readonly ErrorText ContextValueTooLong = ScfdErrorText.Of("selectors.context_value_too_long",
        en: "The value of context key '{ContextKey}' must be at most {MaxLength} characters.",
        ru: "Значение ключа «{ContextKey}» должно быть не длиннее {MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        uz: "«{ContextKey}» kalitining qiymati ko'pi bilan {MaxLength} ta belgidan iborat bo'lishi kerak.");
}
