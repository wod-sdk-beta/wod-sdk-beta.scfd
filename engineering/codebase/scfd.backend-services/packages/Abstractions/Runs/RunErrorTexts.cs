using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the texts of <see cref="RunErrors"/> and of a run no adapter can work.</summary>
public static class RunErrorTexts
{
    /// <summary>Holds the text for an unknown run.</summary>
    public static readonly ErrorText NotFound = ScfdErrorText.Of("runs.not_found",
        en: "The run was not found.",
        ru: "Запуск не найден.",
        uz: "Ishga tushirish topilmadi.");

    /// <summary>Holds the text for a malformed or foreign page token.</summary>
    /// <remarks>The key is older than the dotted form and stays, because clients read it.</remarks>
    public static readonly ErrorText PageTokenInvalid = ScfdErrorText.Of(RunErrors.PageTokenInvalidKey,
        en: "The page token is not valid; start again from the first page.",
        ru: "Токен страницы недействителен; начните снова с первой страницы.",
        uz: "Sahifa tokeni yaroqsiz; birinchi sahifadan qayta boshlang.");

    /// <summary>Holds the text for a range whose start is not before its end.</summary>
    public static readonly ErrorText RangeInvalid = ScfdErrorText.Of("runs.range_invalid",
        en: "The range's from must come before its to.",
        ru: "Начало периода должно быть раньше его конца.",
        uz: "Davrning boshi oxiridan oldin bo'lishi kerak.");

    /// <summary>Holds the text for a list that names too many pipelines.</summary>
    public static readonly ErrorText TooManyPipelines = ScfdErrorText.Of("runs.too_many_pipelines",
        en: "Name at most {max} pipelines, or none to read them all.",
        ru: "Укажите не больше {max, plural, one {# конвейера} few {# конвейеров} many {# конвейеров} other {# конвейера}} "
            + "или ни одного, чтобы получить все.",
        uz: "Ko'pi bilan {max} ta konveyerni ko'rsating yoki hammasini olish uchun hech birini ko'rsatmang.");

    /// <summary>Holds the text for a page of attempts outside its bounds.</summary>
    public static readonly ErrorText AttemptPageInvalid = ScfdErrorText.Of("runs.attempt_page_invalid",
        en: "Use a page size of 1–200 and a nonnegative offset.",
        ru: "Укажите размер страницы от 1 до 200 и неотрицательное смещение.",
        uz: "Sahifa hajmini 1 dan 200 gacha, siljishni esa manfiy bo'lmagan son qilib kiriting.");

    /// <summary>Holds the text for a work kind that is not a member of the enum.</summary>
    public static readonly ErrorText WorkKindUnknown = ScfdErrorText.Of("runs.work_kind_unknown",
        en: "Unknown work kind.",
        ru: "Неизвестный вид работы.",
        uz: "Noma'lum ish turi.");

    /// <summary>Holds the text for a reading pace outside its bounds.</summary>
    public static readonly ErrorText ReadingPaceOutOfRange = ScfdErrorText.Of("content_sources.reading_pace_out_of_range",
        en: "The reading pace must be {From}–{To} ms.",
        ru: "Темп чтения должен быть от {From} до {To} мс.",
        uz: "O'qish sur'ati {From} dan {To} ms gacha bo'lishi kerak.");

    /// <summary>Holds the text for a source address its adapter cannot give.</summary>
    public static readonly ErrorText SourceAddressInvalid = ScfdErrorText.Of("content_sources.address_invalid",
        en: "The adapter's source address is invalid.",
        ru: "Адрес источника в адаптере указан неверно.",
        uz: "Adapterdagi manba manzili noto'g'ri.");

    /// <summary>Holds the text for a source that cannot be read now.</summary>
    public static readonly ErrorText SourceUnavailable = ScfdErrorText.Of("content_sources.unavailable",
        en: "The source is not available for fetching.",
        ru: "Источник сейчас недоступен для чтения.",
        uz: "Manbani hozir o'qib bo'lmaydi.");

    /// <summary>Holds the text for a source that is only imported into.</summary>
    public static readonly ErrorText SourceImportOnly = ScfdErrorText.Of("content_sources.import_only",
        en: "An import source takes submitted listings and has nothing to read.",
        ru: "Это источник импорта: объявления в него присылают, читать в нём нечего.",
        uz: "Bu import manbasi: e'lonlar unga yuboriladi, o'qiladigan narsa yo'q.");

    /// <summary>Holds the text for a source whose package this host does not carry.</summary>
    public static readonly ErrorText SourcePackageNotLoaded = ScfdErrorText.Of("content_sources.package_not_loaded",
        en: "This host has not loaded the package of the source.",
        ru: "Пакет этого источника не загружен на этом сервере.",
        uz: "Bu serverda manbaning paketi yuklanmagan.");

    /// <summary>Holds the text for a pipeline that is not active.</summary>
    public static readonly ErrorText PipelineInactive = ScfdErrorText.Of("pipelines.inactive",
        en: "The pipeline is not active.",
        ru: "Конвейер не активен.",
        uz: "Konveyer faol emas.");

    /// <summary>Holds the text for a pause or resume the source's status forbids.</summary>
    public static readonly ErrorText PipelineStateLocked = ScfdErrorText.Of("pipelines.state_locked",
        en: "The pipeline cannot change state with its current source status.",
        ru: "При текущем статусе источника состояние конвейера изменить нельзя.",
        uz: "Manbaning hozirgi holatida konveyer holatini o'zgartirib bo'lmaydi.");

    /// <summary>Holds the text for a pipeline URL outside its source's host.</summary>
    public static readonly ErrorText PipelineUrlOffHost = ScfdErrorText.Of("pipelines.url_off_host",
        en: "The pipeline URL must remain on its registered source host.",
        ru: "Адрес конвейера должен оставаться на хосте его источника.",
        uz: "Konveyer manzili o'z manbasining xostida qolishi kerak.");

    /// <summary>Holds the text for a stage that is turned off.</summary>
    public static readonly ErrorText StageDisabled = ScfdErrorText.Of("pipelines.stage_disabled",
        en: "This stage is disabled.",
        ru: "Этот этап выключен.",
        uz: "Bu bosqich o'chirilgan.");

    /// <summary>Holds the text for a capture run with no work due.</summary>
    public static readonly ErrorText NothingToCollect = ScfdErrorText.Of("runs.nothing_to_collect",
        en: "Nothing is due to collect.",
        ru: "Сейчас собирать нечего.",
        uz: "Hozir yig'iladigan narsa yo'q.");

    /// <summary>Holds the text for a processing run with no work due.</summary>
    public static readonly ErrorText NothingToProcess = ScfdErrorText.Of("runs.nothing_to_process",
        en: "Nothing is due to process.",
        ru: "Сейчас обрабатывать нечего.",
        uz: "Hozir qayta ishlanadigan narsa yo'q.");

    /// <summary>Holds the text for a work kind no adapter of this host offers.</summary>
    public static readonly ErrorText KindUnsupported = ScfdErrorText.Of("runs.kind_unsupported",
        en: "No registered adapter offers this work kind.",
        ru: "Ни один подключённый адаптер не выполняет этот вид работы.",
        uz: "Ulangan adapterlarning hech biri bu ish turini bajarmaydi.");
}
