using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the texts of subscriptions, previews and pulls.</summary>
public static class SubscriptionErrorTexts
{
    /// <summary>Holds the text for a declaration without its body or its context.</summary>
    public static readonly ErrorText DeclarationRequired = ScfdErrorText.Of("subscriptions.declaration_required",
        en: "A subscription and its routing context are required.",
        ru: "Передайте подписку и её контекст маршрутизации.",
        uz: "Obuna va uning yo'naltirish kontekstini yuboring.");

    /// <summary>Holds the text for a channel subscription without its pipeline.</summary>
    public static readonly ErrorText PipelineRequired = ScfdErrorText.Of("subscriptions.pipeline_required",
        en: "A channel subscription needs its pipeline.",
        ru: "Укажите конвейер, на который оформляется подписка.",
        uz: "Obuna bo'linadigan konveyerni ko'rsating.");

    /// <summary>Holds the text for a name on a channel subscription.</summary>
    public static readonly ErrorText NameWithoutSelector = ScfdErrorText.Of("subscriptions.name_without_selector",
        en: "Only a selector subscription has a name.",
        ru: "Название бывает только у подписки по выборке.",
        uz: "Nom faqat tanlama bo'yicha obunada bo'ladi.");

    /// <summary>Holds the text for a pipeline on a selector subscription.</summary>
    public static readonly ErrorText SelectorWithPipeline = ScfdErrorText.Of("subscriptions.selector_with_pipeline",
        en: "A selector subscription follows no pipeline; its sources are in the selector.",
        ru: "У подписки по выборке нет конвейера: источники задаются в выборке.",
        uz: "Tanlama bo'yicha obuna konveyerni kuzatmaydi: manbalar tanlamada ko'rsatiladi.");

    /// <summary>Holds the text for a filter key on a selector subscription.</summary>
    public static readonly ErrorText SelectorWithFilter = ScfdErrorText.Of("subscriptions.selector_with_filter",
        en: "A selector subscription takes no filter key; its selector is the filter.",
        ru: "Подписке по выборке фильтр не нужен: фильтром служит сама выборка.",
        uz: "Tanlama bo'yicha obunaga filtr kerak emas: tanlamaning o'zi filtr bo'ladi.");

    /// <summary>Holds the text for a selector subscription without a well formed name.</summary>
    public static readonly ErrorText NameMalformed = ScfdErrorText.Of("subscriptions.name_malformed",
        en: "A selector subscription needs a name: a lowercase letter or digit, then up to 63 letters, digits or hyphens.",
        ru: "Дайте подписке по выборке название: строчная латинская буква или цифра, затем до 63 букв, цифр или дефисов.",
        uz: "Tanlama bo'yicha obunaga nom bering: kichik lotin harfi yoki raqam, keyin 63 tagacha harf, raqam yoki defis.");

    /// <summary>Holds the text for a backfill mode that does not fit its lower bound.</summary>
    public static readonly ErrorText BackfillBoundMismatch = ScfdErrorText.Of("subscriptions.backfill_bound_mismatch",
        en: "A since-backfill requires its lower bound; other modes do not accept one.",
        ru: "Начальная дата нужна только для догрузки с даты; в других режимах её не передают.",
        uz: "Sanadan boshlab to'ldirishda boshlanish sanasi shart; boshqa rejimlarda u yuborilmaydi.");

    /// <summary>Holds the text for a backfill that would start in the future.</summary>
    public static readonly ErrorText BackfillInFuture = ScfdErrorText.Of("subscriptions.backfill_in_future",
        en: "The backfill lower bound cannot be in the future.",
        ru: "Дата начала догрузки не может быть в будущем.",
        uz: "To'ldirishning boshlanish sanasi kelajakda bo'lishi mumkin emas.");

    /// <summary>Holds the text for a routing context past its limits.</summary>
    public static readonly ErrorText ContextOutOfLimits = ScfdErrorText.Of("subscriptions.context_out_of_limits",
        en: "Subscription context exceeds its size limits.",
        ru: "Контекст подписки превышает допустимый размер.",
        uz: "Obuna konteksti ruxsat etilgan hajmdan oshib ketdi.");

    /// <summary>Holds the text for a filter key this host cannot apply.</summary>
    public static readonly ErrorText FilterUnknown = ScfdErrorText.Of("subscriptions.filter_unknown",
        en: "The requested post filter is not registered or its key is invalid.",
        ru: "Такого фильтра публикаций нет или его ключ указан неверно.",
        uz: "Bunday post filtri yo'q yoki uning kaliti noto'g'ri.");

    /// <summary>Holds the text for a schema no consumer can ask for.</summary>
    public static readonly ErrorText SchemaUnknown = ScfdErrorText.Of("subscriptions.schema_unknown",
        en: "The schema is not known; use {PostSchema} or {EventSchema}.",
        ru: "Такой схемы нет; используйте {PostSchema} или {EventSchema}.",
        uz: "Bunday sxema yo'q; {PostSchema} yoki {EventSchema} sxemasidan foydalaning.");

    /// <summary>Holds the text for a selector change without its selector.</summary>
    public static readonly ErrorText SelectorRequired = ScfdErrorText.Of("subscriptions.selector_required",
        en: "A selector change needs its selector.",
        ru: "Передайте новую выборку.",
        uz: "Yangi tanlamani yuboring.");

    /// <summary>Holds the text for an overlong name of who changed a selector.</summary>
    public static readonly ErrorText UpdatedByTooLong = ScfdErrorText.Of("subscriptions.updated_by_too_long",
        en: "The changer's name is too long.",
        ru: "Имя автора изменения слишком длинное.",
        uz: "O'zgartirish muallifining ismi juda uzun.");

    /// <summary>Holds the text for a change window that starts in the future.</summary>
    public static readonly ErrorText WindowInFuture = ScfdErrorText.Of("subscriptions.window_in_future",
        en: "The window's lower bound cannot be in the future.",
        ru: "Начало периода не может быть в будущем.",
        uz: "Davrning boshi kelajakda bo'lishi mumkin emas.");

    /// <summary>Holds the text for a change window that reaches too far back.</summary>
    public static readonly ErrorText WindowTooOld = ScfdErrorText.Of("subscriptions.window_too_old",
        en: "The window cannot reach back more than {MaxDays} days.",
        ru: "Период не может начинаться раньше чем {MaxDays, plural, one {# день} few {# дня} many {# дней} other {# дня}} назад.",
        uz: "Davr {MaxDays} kundan oldin boshlanishi mumkin emas.");

    /// <summary>Holds the text for a preview without a selector.</summary>
    public static readonly ErrorText PreviewSelectorRequired = ScfdErrorText.Of("subscriptions.preview_selector_required",
        en: "A preview needs a selector.",
        ru: "Для предпросмотра передайте выборку.",
        uz: "Oldindan ko'rish uchun tanlamani yuboring.");

    /// <summary>Holds the text for a sample count out of range.</summary>
    public static readonly ErrorText SamplesOutOfRange = ScfdErrorText.Of("subscriptions.samples_out_of_range",
        en: "Samples must be between {From} and {To}.",
        ru: "Число примеров должно быть от {From} до {To}.",
        uz: "Namunalar soni {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a preview window that starts in the future.</summary>
    public static readonly ErrorText PreviewWindowInFuture = ScfdErrorText.Of("subscriptions.preview_window_in_future",
        en: "The preview window cannot start in the future.",
        ru: "Период предпросмотра не может начинаться в будущем.",
        uz: "Oldindan ko'rish davri kelajakdan boshlanishi mumkin emas.");

    /// <summary>Holds the text for a preview window that reaches too far back.</summary>
    public static readonly ErrorText PreviewWindowTooOld = ScfdErrorText.Of("subscriptions.preview_window_too_old",
        en: "The preview window reaches at most {MaxDays} days back.",
        ru: "Период предпросмотра не может начинаться раньше чем {MaxDays, plural, one {# день} few {# дня} many {# дней} other {# дня}} назад.",
        uz: "Oldindan ko'rish davri {MaxDays} kundan oldin boshlanishi mumkin emas.");

    /// <summary>Holds the text for a state a subscription cannot take.</summary>
    public static readonly ErrorText StateUnknown = ScfdErrorText.Of("subscriptions.state_unknown",
        en: "The subscription state is not one of active, suspended or archived.",
        ru: "Такого состояния подписки нет: допустимы active, suspended и archived.",
        uz: "Obunaning bunday holati yo'q: active, suspended yoki archived bo'lishi kerak.");

    /// <summary>Holds the text for a cursor that is not one of the subscription's.</summary>
    public static readonly ErrorText CursorInvalid = ScfdErrorText.Of("subscriptions.cursor_invalid",
        en: "The cursor is malformed or belongs to a different subscription.",
        ru: "Курсор повреждён или относится к другой подписке.",
        uz: "Kursor buzilgan yoki boshqa obunaga tegishli.");

    /// <summary>Holds the text for a subscription that is unknown, or that the caller cannot see.</summary>
    public static readonly ErrorText NotFound = ScfdErrorText.Of("subscriptions.not_found",
        en: "The subscription was not found.",
        ru: "Подписка не найдена.",
        uz: "Obuna topilmadi.");

    /// <summary>Holds the text for a tenant the caller cannot act for.</summary>
    public static readonly ErrorText TenantNotFound = ScfdErrorText.Of("subscriptions.tenant_not_found",
        en: "The tenant was not found.",
        ru: "Рабочее пространство не найдено.",
        uz: "Ish maydoni topilmadi.");

    /// <summary>Holds the text for a tenant that is missing or suspended.</summary>
    public static readonly ErrorText TenantInactive = ScfdErrorText.Of("subscriptions.tenant_inactive",
        en: "Active tenant not found.",
        ru: "Действующее рабочее пространство не найдено.",
        uz: "Faol ish maydoni topilmadi.");

    /// <summary>Holds the text for a channel's pipeline that does not exist.</summary>
    public static readonly ErrorText PipelineNotFound = ScfdErrorText.Of("subscriptions.pipeline_not_found",
        en: "Pipeline not found.",
        ru: "Конвейер не найден.",
        uz: "Konveyer topilmadi.");

    /// <summary>Holds the text for a channel the tenant already has.</summary>
    public static readonly ErrorText ChannelTaken = ScfdErrorText.Of("subscriptions.channel_taken",
        en: "The tenant already has this subscription: the same pipeline, schema, filter and context.",
        ru: "Такая подписка у рабочего пространства уже есть: тот же конвейер, схема, фильтр и контекст.",
        uz: "Ish maydonida bunday obuna allaqachon bor: konveyer, sxema, filtr va kontekst bir xil.");

    /// <summary>Holds the text for a name another subscription of the tenant holds.</summary>
    public static readonly ErrorText NameTaken = ScfdErrorText.Of("subscriptions.name_taken",
        en: "The tenant already has a subscription named '{name}'.",
        ru: "У рабочего пространства уже есть подписка «{name}».",
        uz: "Ish maydonida «{name}» nomli obuna allaqachon bor.");

    /// <summary>Holds the text for a selector change of a channel subscription.</summary>
    public static readonly ErrorText NotASelector = ScfdErrorText.Of("subscriptions.not_a_selector",
        en: "Only a selector subscription has a selector.",
        ru: "Выборка есть только у подписки по выборке.",
        uz: "Tanlama faqat tanlama bo'yicha obunada bo'ladi.");

    /// <summary>Holds the text for a selector change of an archived subscription.</summary>
    public static readonly ErrorText ArchivedSelectorLocked = ScfdErrorText.Of("subscriptions.archived_selector_locked",
        en: "An archived subscription cannot change its selector.",
        ru: "У подписки в архиве выборку изменить нельзя.",
        uz: "Arxivdagi obunaning tanlamasini o'zgartirib bo'lmaydi.");

    /// <summary>Holds the text for a state change of an archived subscription.</summary>
    public static readonly ErrorText ArchivedIsFinal = ScfdErrorText.Of("subscriptions.archived_is_final",
        en: "An archived subscription stays archived.",
        ru: "Подписку из архива вернуть нельзя.",
        uz: "Arxivdagi obunani qaytarib bo'lmaydi.");

    /// <summary>Holds the text for a change window with more new posts than one change judges.</summary>
    public static readonly ErrorText WindowTooLarge = ScfdErrorText.Of("subscriptions.window_too_large",
        en: "The window holds more than {max} posts the subscription does not hold; narrow it.",
        ru: "В периоде больше {max, plural, one {# публикации} few {# публикаций} many {# публикаций} other {# публикации}}, "
            + "которых нет в подписке; сузьте период.",
        uz: "Davrda obunada yo'q postlar {max} tadan ko'p; davrni qisqartiring.");

    /// <summary>Holds the text for a domain key that is no active node of the taxonomy.</summary>
    public static readonly ErrorText TaxonomyNodeInactive = ScfdErrorText.Of("subscriptions.taxonomy_node_inactive",
        en: "Domain key '{key}' is not an active taxonomy node.",
        ru: "Категории «{key}» нет среди действующих.",
        uz: "«{key}» turkumi amaldagi turkumlar orasida yo'q.");

    /// <summary>Holds the text for a source ref that names no stored content publisher.</summary>
    public static readonly ErrorText ContentPublisherUnknown = ScfdErrorText.Of("subscriptions.content_publisher_unknown",
        en: "Content publisher {id} does not exist.",
        ru: "Издателя {id} нет.",
        uz: "{id} noshiri mavjud emas.");

    /// <summary>Holds the text for a source ref that names no stored content source.</summary>
    public static readonly ErrorText ContentSourceUnknown = ScfdErrorText.Of("subscriptions.content_source_unknown",
        en: "Source {id} does not exist.",
        ru: "Источника {id} нет.",
        uz: "{id} manbasi mavjud emas.");

    /// <summary>Holds the text for a source ref that names no stored pipeline.</summary>
    public static readonly ErrorText PipelineUnknown = ScfdErrorText.Of("subscriptions.pipeline_unknown",
        en: "Pipeline {id} does not exist.",
        ru: "Конвейера {id} нет.",
        uz: "{id} konveyeri mavjud emas.");

    /// <summary>Holds the text for a caller who may not list subscriptions.</summary>
    public static readonly ErrorText ListForbidden = ScfdErrorText.Of("subscriptions.list_forbidden",
        en: "The caller cannot list subscriptions.",
        ru: "У вас нет права смотреть список подписок.",
        uz: "Obunalar ro'yxatini ko'rish huquqingiz yo'q.");
}
