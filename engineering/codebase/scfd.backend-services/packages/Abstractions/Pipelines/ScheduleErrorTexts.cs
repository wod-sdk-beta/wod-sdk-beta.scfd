using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the texts of a schedule row's rules, its stage settings included.</summary>
public static class ScheduleErrorTexts
{
    /// <summary>Holds the text for a work kind no row may run.</summary>
    public static readonly ErrorText TypeUnschedulable = ScfdErrorText.Of("schedules.type_unschedulable",
        en: "A schedule row cannot run '{Type}'; declare a sweep as Post Preview Capture, refresh and check rows.",
        ru: "Вид работы «{Type}» нельзя поставить в расписание; обход задают строками «Сбор карточек», «Обновление» и «Проверка».",
        uz: "«{Type}» ish turini jadvalga qo'yib bo'lmaydi; aylanib chiqish «Kartochkalarni yig'ish», «Yangilash» va «Tekshiruv» qatorlari bilan beriladi.");

    /// <summary>Holds the text for a second row of one work kind.</summary>
    public static readonly ErrorText TypeRepeated = ScfdErrorText.Of("schedules.type_repeated",
        en: "A pipeline holds one schedule row per kind; '{Type}' repeats.",
        ru: "У конвейера одно расписание на каждый вид работы; «{Type}» повторяется.",
        uz: "Konveyerda har bir ish turiga bitta jadval bo'ladi; «{Type}» takrorlangan.");

    /// <summary>Holds the text for an interval shorter than its kind's floor.</summary>
    public static readonly ErrorText IntervalTooShort = ScfdErrorText.Of("schedules.interval_too_short",
        en: "An interval schedule runs every {MinMinutes} minutes or more.",
        ru: "Интервал должен быть не меньше {MinMinutes, plural, one {# минуты} few {# минут} many {# минут} other {# минуты}}.",
        uz: "Oraliq kamida {MinMinutes} daqiqa bo'lishi kerak.");

    /// <summary>Holds the text for a follow-up interval shorter than its floor.</summary>
    public static readonly ErrorText FollowUpIntervalTooShort = ScfdErrorText.Of("schedules.follow_up_interval_too_short",
        en: "A Post FollowUp Capture interval schedule runs every {MinSeconds} seconds or more.",
        ru: "Интервал сбора подробностей должен быть не меньше {MinSeconds, plural, one {# секунды} few {# секунд} many {# секунд} other {# секунды}}.",
        uz: "Tafsilotlarni yig'ish oralig'i kamida {MinSeconds} soniya bo'lishi kerak.");

    /// <summary>Holds the text for a shortest adaptive interval under its kind's floor.</summary>
    public static readonly ErrorText AdaptiveIntervalTooShort = ScfdErrorText.Of("schedules.adaptive_interval_too_short",
        en: "An adaptive schedule needs a shortest interval of at least {MinMinutes} minutes.",
        ru: "Минимальный интервал должен быть не меньше {MinMinutes, plural, one {# минуты} few {# минут} many {# минут} other {# минуты}}.",
        uz: "Eng kichik oraliq kamida {MinMinutes} daqiqa bo'lishi kerak.");

    /// <summary>Holds the text for a follow-up's shortest adaptive interval under its floor.</summary>
    public static readonly ErrorText FollowUpAdaptiveIntervalTooShort = ScfdErrorText.Of("schedules.follow_up_adaptive_interval_too_short",
        en: "An adaptive schedule needs a shortest interval of at least {MinSeconds} seconds.",
        ru: "Минимальный интервал должен быть не меньше {MinSeconds, plural, one {# секунды} few {# секунд} many {# секунд} other {# секунды}}.",
        uz: "Eng kichik oraliq kamida {MinSeconds} soniya bo'lishi kerak.");

    /// <summary>Holds the text for a longest adaptive interval that is missing or under the shortest.</summary>
    public static readonly ErrorText AdaptiveRangeInverted = ScfdErrorText.Of("schedules.adaptive_range_inverted",
        en: "An adaptive schedule needs a longest interval at or above its shortest one.",
        ru: "Максимальный интервал не может быть меньше минимального.",
        uz: "Eng katta oraliq eng kichigidan kam bo'lishi mumkin emas.");

    /// <summary>Holds the text for a cron expression on an interval row.</summary>
    public static readonly ErrorText IntervalWithCron = ScfdErrorText.Of("schedules.interval_with_cron",
        en: "An interval schedule takes no cron expression.",
        ru: "Расписанию с интервалом не нужно выражение cron.",
        uz: "Oraliqli jadvalga cron ifodasi kerak emas.");

    /// <summary>Holds the text for an interval on a cron row.</summary>
    public static readonly ErrorText CronWithInterval = ScfdErrorText.Of("schedules.cron_with_interval",
        en: "A cron schedule takes no interval.",
        ru: "Расписанию cron не нужен интервал.",
        uz: "Cron jadvaliga oraliq kerak emas.");

    /// <summary>Holds the text for a cron expression without five or six fields.</summary>
    public static readonly ErrorText CronFieldsMissing = ScfdErrorText.Of("schedules.cron_fields_missing",
        en: "A cron schedule needs a five- or six-field cron expression.",
        ru: "Выражение cron состоит из пяти или шести полей.",
        uz: "Cron ifodasi besh yoki olti maydondan iborat bo'ladi.");

    /// <summary>Holds the text for a cron expression that does not parse.</summary>
    public static readonly ErrorText CronUnreadable = ScfdErrorText.Of("schedules.cron_unreadable",
        en: "The {Kind} schedule's cron expression '{Cron}' cannot be read.",
        ru: "Расписание «{Kind}»: выражение cron «{Cron}» не удаётся прочитать.",
        uz: "«{Kind}» jadvali: «{Cron}» cron ifodasini o'qib bo'lmadi.");

    /// <summary>Holds the text for a cron expression with no occurrence.</summary>
    public static readonly ErrorText CronNeverDue = ScfdErrorText.Of("schedules.cron_never_due",
        en: "The {Kind} schedule never falls due: its cron expression '{Cron}' names no time that occurs.",
        ru: "Расписание «{Kind}» никогда не сработает: такого времени, как в выражении cron «{Cron}», не бывает.",
        uz: "«{Kind}» jadvali hech qachon ishlamaydi: «{Cron}» cron ifodasidagi vaqt hech qachon kelmaydi.");

    /// <summary>Holds the text for a cron expression with no occurrence inside the daily window.</summary>
    public static readonly ErrorText CronOutsideWindow = ScfdErrorText.Of("schedules.cron_outside_window",
        en: "The {Kind} schedule never falls due: its cron expression '{Cron}' names no time inside its daily window.",
        ru: "Расписание «{Kind}» никогда не сработает: время по выражению cron «{Cron}» не попадает в суточное окно.",
        uz: "«{Kind}» jadvali hech qachon ishlamaydi: «{Cron}» cron ifodasidagi vaqt kunlik oynaga tushmaydi.");

    /// <summary>Holds the text for an interval that leaves the row no time to run.</summary>
    public static readonly ErrorText IntervalNeverDue = ScfdErrorText.Of("schedules.interval_never_due",
        en: "The {Kind} schedule never falls due: its interval is too long.",
        ru: "Расписание «{Kind}» никогда не сработает: интервал слишком большой.",
        uz: "«{Kind}» jadvali hech qachon ishlamaydi: oraliq juda uzun.");

    /// <summary>Holds the text for an unknown time zone.</summary>
    public static readonly ErrorText TimeZoneUnknown = ScfdErrorText.Of("schedules.time_zone_unknown",
        en: "'{TimeZone}' is not a known time zone.",
        ru: "Часовой пояс «{TimeZone}» неизвестен.",
        uz: "«{TimeZone}» vaqt mintaqasi noma'lum.");

    /// <summary>Holds the text for a daily window of no length.</summary>
    public static readonly ErrorText WindowEmpty = ScfdErrorText.Of("schedules.window_empty",
        en: "A schedule window must not open and close at the same time.",
        ru: "Суточное окно не может начинаться и заканчиваться в одно время.",
        uz: "Kunlik oyna bir vaqtning o'zida boshlanib tugashi mumkin emas.");

    /// <summary>Holds the text for a setting of another work kind's stage.</summary>
    public static readonly ErrorText StageSettingForeign = ScfdErrorText.Of("schedules.stage_setting_foreign",
        en: "These stage settings do not apply to this work kind.",
        ru: "Эти настройки этапа не подходят к этому виду работы.",
        uz: "Bu bosqich sozlamalari ushbu ish turiga mos emas.");

    /// <summary>Holds the text for a stage that names its own catalog address.</summary>
    public static readonly ErrorText StageCatalogStated = ScfdErrorText.Of("schedules.stage_catalog_stated",
        en: "Discovery entry points come from the content source catalog.",
        ru: "Начальные адреса указывать не нужно: их задаёт каталог источника.",
        uz: "Boshlang'ich manzillarni ko'rsatish shart emas: ular manba katalogidan olinadi.");

    /// <summary>Holds the text for a follow-up batch outside its range.</summary>
    public static readonly ErrorText FollowUpBatchOutOfRange = ScfdErrorText.Of("schedules.follow_up_batch_out_of_range",
        en: "The Post FollowUp Capture batch size must be {From}–{To}.",
        ru: "Размер пакета этапа «Сбор подробностей» должен быть от {From} до {To}.",
        uz: "«Tafsilotlarni yig'ish» bosqichida bir martada olinadigan postlar soni {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a processing batch outside its range.</summary>
    public static readonly ErrorText ProcessingBatchOutOfRange = ScfdErrorText.Of("schedules.processing_batch_out_of_range",
        en: "The Post Content Processing batch size must be {From}–{To}.",
        ru: "Размер пакета этапа «Обработка содержимого» должен быть от {From} до {To}.",
        uz: "«Mazmunni qayta ishlash» bosqichida bir martada olinadigan postlar soni {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a request gap outside its range.</summary>
    public static readonly ErrorText GapOutOfRange = ScfdErrorText.Of("schedules.gap_out_of_range",
        en: "The request gap must be {From}–{To} ms.",
        ru: "Интервал между запросами должен быть от {From} до {To} мс.",
        uz: "So'rovlar orasidagi oraliq {From} dan {To} ms gacha bo'lishi kerak.");

    /// <summary>Holds the text for a number of parallel fetches outside its range.</summary>
    public static readonly ErrorText ParallelOutOfRange = ScfdErrorText.Of("schedules.parallel_out_of_range",
        en: "Parallel fetches must be {From}–{To}.",
        ru: "Число параллельных загрузок должно быть от {From} до {To}.",
        uz: "Parallel yuklashlar soni {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a prompt version of zero or less.</summary>
    public static readonly ErrorText PromptVersionNotPositive = ScfdErrorText.Of("schedules.prompt_version_not_positive",
        en: "The prompt version must be a positive integer.",
        ru: "Версия промпта должна быть целым числом больше нуля.",
        uz: "Prompt versiyasi noldan katta butun son bo'lishi kerak.");

    /// <summary>Holds the text for a processor the host does not have.</summary>
    public static readonly ErrorText ProcessorUnknown = ScfdErrorText.Of("schedules.processor_unknown",
        en: "Select a registered capture processor.",
        ru: "Выберите обработчик из списка.",
        uz: "Ro'yxatdagi qayta ishlovchini tanlang.");

    /// <summary>Holds the text for a model given to the processor that uses none.</summary>
    public static readonly ErrorText ModelUnused = ScfdErrorText.Of("schedules.model_unused",
        en: "The saved-reading processor does not use a model; select a model processor.",
        ru: "Обработчик «Сохранённые данные» не использует модель; выберите обработчик с моделью.",
        uz: "«Saqlangan ma'lumotlar» qayta ishlovchisi modeldan foydalanmaydi; model bilan ishlaydiganini tanlang.");
}
