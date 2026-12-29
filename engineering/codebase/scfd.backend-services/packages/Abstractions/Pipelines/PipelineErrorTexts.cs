using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the texts of a pipeline's rules: its scope, limits, steps and list of schedules.</summary>
public static class PipelineErrorTexts
{
    /// <summary>Holds the text for a path restriction with no path to stay under.</summary>
    public static readonly ErrorText ScopeUrlMissing = ScfdErrorText.Of("pipelines.scope_url_missing",
        en: "A path-restricted scope needs a starting URL.",
        ru: "Для ограничения по пути укажите начальный адрес.",
        uz: "Yo'l bo'yicha cheklash uchun boshlang'ich manzilni kiriting.");

    /// <summary>Holds the text for a starting address that is no http(s) URL.</summary>
    public static readonly ErrorText ScopeUrlMalformed = ScfdErrorText.Of("pipelines.scope_url_malformed",
        en: "A pipeline's scope URL must be an absolute http(s) URL.",
        ru: "Укажите полный адрес, который начинается с http:// или https://.",
        uz: "http:// yoki https:// bilan boshlanadigan to'liq manzilni kiriting.");

    /// <summary>Holds the text for a scope parameter without a name.</summary>
    public static readonly ErrorText ScopeParameterUnnamed = ScfdErrorText.Of("pipelines.scope_parameter_unnamed",
        en: "A pipeline's scope parameter needs a name.",
        ru: "Укажите название параметра.",
        uz: "Parametr nomini kiriting.");

    /// <summary>Holds the text for a scope parameter under the name of the address.</summary>
    public static readonly ErrorText ScopeParameterReserved = ScfdErrorText.Of("pipelines.scope_parameter_reserved",
        en: "A scope parameter cannot be named url; state the address as the scope's URL.",
        ru: "Параметр не может называться url: укажите адрес в поле адреса.",
        uz: "Parametr url deb nomlanmaydi: manzilni manzil maydoniga kiriting.");

    /// <summary>Holds the text for a scope parameter stated twice.</summary>
    public static readonly ErrorText ScopeParameterRepeated = ScfdErrorText.Of("pipelines.scope_parameter_repeated",
        en: "A pipeline's scope states the parameter '{Parameter}' twice.",
        ru: "Параметр «{Parameter}» указан дважды.",
        uz: "«{Parameter}» parametri ikki marta ko'rsatilgan.");

    /// <summary>Holds the text for a scope whose key is too long.</summary>
    public static readonly ErrorText ScopeTooLong = ScfdErrorText.Of("pipelines.scope_too_long",
        en: "A pipeline's scope must stay within {MaxLength} characters.",
        ru: "Адрес и параметры вместе занимают больше {MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        uz: "Manzil va parametrlar birga {MaxLength} ta belgidan oshmasligi kerak.");

    /// <summary>Holds the text for a page size outside its range.</summary>
    public static readonly ErrorText PageSizeOutOfRange = ScfdErrorText.Of("pipelines.page_size_out_of_range",
        en: "PageSize must be {From}–{To}.",
        ru: "Размер страницы должен быть от {From} до {To}.",
        uz: "Sahifa hajmi {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a number of pages outside its range.</summary>
    public static readonly ErrorText MaxPagesOutOfRange = ScfdErrorText.Of("pipelines.max_pages_out_of_range",
        en: "MaxPages must be {From}–{To}.",
        ru: "Лимит страниц должен быть от {From} до {To}.",
        uz: "Sahifalar limiti {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a number of items outside its range.</summary>
    public static readonly ErrorText MaxItemsOutOfRange = ScfdErrorText.Of("pipelines.max_items_out_of_range",
        en: "MaxItems must be {From}–{To}.",
        ru: "Лимит публикаций должен быть от {From} до {To}.",
        uz: "Postlar limiti {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a run budget of zero or less.</summary>
    public static readonly ErrorText RunBudgetNotPositive = ScfdErrorText.Of("pipelines.run_budget_not_positive",
        en: "Run budgets must be positive.",
        ru: "Лимит запуска должен быть больше нуля.",
        uz: "Ishga tushirish limiti noldan katta bo'lishi kerak.");

    /// <summary>Holds the text for a malformed step key.</summary>
    public static readonly ErrorText StepKeyMalformed = ScfdErrorText.Of("pipelines.step_key_malformed",
        en: "The step key '{Step}' must match {Pattern}.",
        ru: "Ключ шага «{Step}» не соответствует шаблону {Pattern}.",
        uz: "«{Step}» qadam kaliti {Pattern} andozasiga mos emas.");

    /// <summary>Holds the text for a malformed lane of a step.</summary>
    public static readonly ErrorText StepLaneMalformed = ScfdErrorText.Of("pipelines.step_lane_malformed",
        en: "The lane of step '{Step}' must match {Pattern}.",
        ru: "Название очереди шага «{Step}» не соответствует шаблону {Pattern}.",
        uz: "«{Step}» qadami navbatining nomi {Pattern} andozasiga mos emas.");

    /// <summary>Holds the text for a step's monthly cap below zero.</summary>
    public static readonly ErrorText StepCapNegative = ScfdErrorText.Of("pipelines.step_cap_negative",
        en: "The step '{Step}' has a negative monthly cap.",
        ru: "Месячный лимит расходов шага «{Step}» не может быть меньше нуля.",
        uz: "«{Step}» qadamining oylik xarajat limiti noldan kam bo'lishi mumkin emas.");

    /// <summary>Holds the text for a list that schedules capture beside a stage that does its work.</summary>
    public static readonly ErrorText SchedulePathsConflict = ScfdErrorText.Of("pipelines.schedule_paths_conflict",
        en: "A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.",
        ru: "Для раздела работает либо «Полный сбор», либо этапы «Сбор карточек» и «Сбор подробностей», но не вместе.",
        uz: "Bo'limda yo «To'liq yig'ish», yo «Kartochkalarni yig'ish» va «Tafsilotlarni yig'ish» bosqichlari ishlaydi, ikkalasi birga emas.");

    /// <summary>Holds the text for limits set by a caller that is no operator.</summary>
    public static readonly ErrorText LimitsOperatorOnly = ScfdErrorText.Of("pipelines.limits_operator_only",
        en: "Only the operator sets a pipeline's limits.",
        ru: "Лимиты конвейера задаёт только оператор.",
        uz: "Konveyer limitlarini faqat operator belgilaydi.");

    /// <summary>Holds the text for a stage's pace set by a caller that is no operator.</summary>
    public static readonly ErrorText PacingOperatorOnly = ScfdErrorText.Of("pipelines.pacing_operator_only",
        en: "Only an operator sets a stage's request gap and parallel fetches; they pace a host every tenant shares.",
        ru: "Интервал между запросами и число параллельных загрузок задаёт только оператор: сайт общий для всех рабочих пространств.",
        uz: "So'rovlar orasidagi oraliq va parallel yuklashlar sonini faqat operator belgilaydi: sayt barcha ish maydonlari uchun umumiy.");

    /// <summary>Holds the text for a port named by a caller that is no operator.</summary>
    public static readonly ErrorText PortOperatorOnly = ScfdErrorText.Of("pipelines.port_operator_only",
        en: "Only an operator names a port other than the scheme's default in a pipeline's scope URL.",
        ru: "Нестандартный порт в адресе указывает только оператор.",
        uz: "Manzilda nostandart portni faqat operator ko'rsatadi.");

    /// <summary>Holds the text for a discovery status that does not exist.</summary>
    public static readonly ErrorText DiscoveryStatusUnknown = ScfdErrorText.Of("discoveries.status_unknown",
        en: "Use a known discovery status.",
        ru: "Такого статуса находки нет.",
        uz: "Topilmaning bunday holati yo'q.");
}
