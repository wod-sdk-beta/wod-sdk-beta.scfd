using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Holds the texts of a selector subscription's cutover: diff, explain and adopt.</summary>
public static class SubscriptionOperationErrorTexts
{
    /// <summary>Holds the text for a diff without its request.</summary>
    public static readonly ErrorText DiffRequired = ScfdErrorText.Of("subscriptions.diff_required",
        en: "A diff needs its request.",
        ru: "Передайте запрос на сравнение.",
        uz: "Solishtirish so'rovini yuboring.");

    /// <summary>Holds the text for a diff window that starts in the future.</summary>
    public static readonly ErrorText DiffWindowInFuture = ScfdErrorText.Of("subscriptions.diff_window_in_future",
        en: "The diff window cannot start in the future.",
        ru: "Период сравнения не может начинаться в будущем.",
        uz: "Solishtirish davri kelajakdan boshlanishi mumkin emas.");

    /// <summary>Holds the text for a diff window that reaches too far back.</summary>
    public static readonly ErrorText DiffWindowTooOld = ScfdErrorText.Of("subscriptions.diff_window_too_old",
        en: "The diff window reaches at most {MaxDays} days back.",
        ru: "Период сравнения не может начинаться раньше чем {MaxDays, plural, one {# день} few {# дня} many {# дней} other {# дня}} назад.",
        uz: "Solishtirish davri {MaxDays} kundan oldin boshlanishi mumkin emas.");

    /// <summary>Holds the text for a diff of a channel subscription.</summary>
    public static readonly ErrorText DiffNeedsSelector = ScfdErrorText.Of("subscriptions.diff_needs_selector",
        en: "Only a selector subscription can be compared with a filter.",
        ru: "С фильтром сравнивают только подписку по выборке.",
        uz: "Filtr bilan faqat tanlama bo'yicha obunani solishtirish mumkin.");

    /// <summary>Holds the text for a diff window with more posts than one diff reads.</summary>
    public static readonly ErrorText DiffWindowTooLarge = ScfdErrorText.Of("subscriptions.diff_window_too_large",
        en: "The window holds more than {max} posts; narrow it.",
        ru: "В периоде больше {max, plural, one {# публикации} few {# публикаций} many {# публикаций} other {# публикации}}; сузьте его.",
        uz: "Davrda postlar {max} tadan ko'p; davrni qisqartiring.");

    /// <summary>Holds the text for an explanation on a channel subscription.</summary>
    public static readonly ErrorText ExplainNeedsSelector = ScfdErrorText.Of("subscriptions.explain_needs_selector",
        en: "Only a selector subscription has a verdict to explain.",
        ru: "Объяснить решение можно только для подписки по выборке.",
        uz: "Qarorni faqat tanlama bo'yicha obuna uchun tushuntirish mumkin.");

    /// <summary>Holds the text for an adoption without the subscriptions to adopt from.</summary>
    public static readonly ErrorText AdoptionSourcesRequired = ScfdErrorText.Of("subscriptions.adoption_sources_required",
        en: "An adoption needs the subscriptions to adopt from.",
        ru: "Укажите подписки, из которых переносить публикации.",
        uz: "Postlar ko'chiriladigan obunalarni ko'rsating.");

    /// <summary>Holds the text for an adoption from an empty list.</summary>
    public static readonly ErrorText AdoptionSourcesEmpty = ScfdErrorText.Of("subscriptions.adoption_sources_empty",
        en: "An adoption needs at least one subscription to adopt from.",
        ru: "Укажите хотя бы одну подписку, из которой переносить публикации.",
        uz: "Postlar ko'chiriladigan kamida bitta obunani ko'rsating.");

    /// <summary>Holds the text for a subscription told to adopt from itself.</summary>
    public static readonly ErrorText AdoptionOfItself = ScfdErrorText.Of("subscriptions.adoption_of_itself",
        en: "A subscription cannot adopt its own posts.",
        ru: "Подписка не может переносить публикации из самой себя.",
        uz: "Obunaning postlarini o'ziga ko'chirib bo'lmaydi.");

    /// <summary>Holds the text for an adoption into a channel subscription.</summary>
    public static readonly ErrorText AdoptionNeedsSelector = ScfdErrorText.Of("subscriptions.adoption_needs_selector",
        en: "Only a selector subscription adopts posts.",
        ru: "Публикации переносят только в подписку по выборке.",
        uz: "Postlar faqat tanlama bo'yicha obunaga ko'chiriladi.");

    /// <summary>Holds the text for an adoption into a subscription that is not active.</summary>
    public static readonly ErrorText AdoptionNeedsActive = ScfdErrorText.Of("subscriptions.adoption_needs_active",
        en: "Only an active selector subscription adopts posts.",
        ru: "Публикации переносят только в активную подписку по выборке.",
        uz: "Postlar faqat faol tanlama bo'yicha obunaga ko'chiriladi.");

    /// <summary>Holds the text for a subscription that changed while an adoption judged its posts.</summary>
    public static readonly ErrorText AdoptionOutdated = ScfdErrorText.Of("subscriptions.adoption_outdated",
        en: "The subscription changed while its posts were judged; adopt again.",
        ru: "Пока проверялись публикации, подписка изменилась; повторите перенос.",
        uz: "Postlar tekshirilayotganda obuna o'zgardi; ko'chirishni qaytadan bajaring.");

    /// <summary>Holds the text for an adoption from a subscription that does not exist.</summary>
    public static readonly ErrorText AdoptionSourceNotFound = ScfdErrorText.Of("subscriptions.adoption_source_not_found",
        en: "Subscription {id} not found.",
        ru: "Подписка {id} не найдена.",
        uz: "{id} obunasi topilmadi.");

    /// <summary>Holds the text for an adoption across tenants.</summary>
    public static readonly ErrorText AdoptionAcrossTenants = ScfdErrorText.Of("subscriptions.adoption_across_tenants",
        en: "Every subscription of an adoption belongs to one tenant.",
        ru: "Все подписки переноса должны принадлежать одному рабочему пространству.",
        uz: "Ko'chirishda qatnashadigan barcha obunalar bitta ish maydoniga tegishli bo'lishi kerak.");
}
