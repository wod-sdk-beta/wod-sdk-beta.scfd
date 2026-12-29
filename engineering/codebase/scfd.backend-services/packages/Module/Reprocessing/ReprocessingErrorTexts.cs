using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Holds the texts of the re-run and eval set errors.</summary>
internal static class ReprocessingErrorTexts
{
    /// <summary>Holds the text for a tag re-run in a host with tagging off.</summary>
    internal static readonly ErrorText TaggingOff = ScfdErrorText.Of("processing.tagging_off",
        en: "Tagging is off in this host: set {section}:Enabled before re-running post-tags.",
        ru: "На этом сервере простановка тегов выключена: включите {section}:Enabled, прежде чем перезапускать post-tags.",
        uz: "Bu serverda teg qo'yish o'chirilgan: post-tags ni qayta ishga tushirishdan oldin {section}:Enabled ni yoqing.");

    /// <summary>Holds the text for an unknown re-run.</summary>
    internal static readonly ErrorText RerunNotFound = ScfdErrorText.Of("processing.rerun_not_found",
        en: "The re-run was not found.",
        ru: "Повторный запуск не найден.",
        uz: "Qayta ishga tushirish topilmadi.");

    /// <summary>Holds the text for a host without the shared AI eval bench.</summary>
    internal static readonly ErrorText EvalBenchMissing = ScfdErrorText.Of("processing.eval_bench_missing",
        en: "The shared AI eval bench is not composed in this host.",
        ru: "На этом сервере не подключён общий стенд оценки ИИ.",
        uz: "Bu serverda umumiy AI baholash stendi ulanmagan.");

    /// <summary>Holds the text for filling a set that evaluates another use case.</summary>
    internal static readonly ErrorText EvalSetOfAnotherUseCase = ScfdErrorText.Of("processing.eval_set_use_case",
        en: "The set evaluates {existing}, not {useCase}.",
        ru: "Этот набор оценивает {existing}, а не {useCase}.",
        uz: "Bu to'plam {useCase} ni emas, {existing} ni baholaydi.");

    /// <summary>Holds the text for a malformed eval set key.</summary>
    internal static readonly ErrorText SetKeyMalformed = ScfdErrorText.Of("processing.eval_set_key_malformed",
        en: "A set key is lowercase letters, digits and hyphens.",
        ru: "Ключ набора состоит из строчных букв, цифр и дефисов.",
        uz: "To'plam kaliti kichik harflar, raqamlar va defislardan iborat bo'ladi.");

    /// <summary>Holds the text for a use case an eval set cannot take.</summary>
    internal static readonly ErrorText UseCaseUnknown = ScfdErrorText.Of("processing.use_case_unknown",
        en: "The use case is one of {UseCases}.",
        ru: "Задача ИИ должна быть одной из: {UseCases}.",
        uz: "AI vazifasi quyidagilardan biri bo'lishi kerak: {UseCases}.");

    /// <summary>Holds the text for a sample size out of range.</summary>
    internal static readonly ErrorText SampleOutOfRange = ScfdErrorText.Of("processing.sample_out_of_range",
        en: "Sample {From} to {To} posts.",
        ru: "Отберите от {From} до {To, plural, one {# публикации} few {# публикаций} many {# публикаций} other {# публикации}}.",
        uz: "{From} tadan {To} tagacha post tanlang.");

    /// <summary>Holds the text for a list of more sources than one request takes.</summary>
    internal static readonly ErrorText TooManySources = ScfdErrorText.Of("processing.too_many_sources",
        en: "List at most {MaxCount} sources.",
        ru: "Укажите не больше {MaxCount, plural, one {# источника} few {# источников} many {# источников} other {# источника}}.",
        uz: "Ko'pi bilan {MaxCount} ta manba ko'rsating.");

    /// <summary>Holds the text for initial expected answers of an unknown kind.</summary>
    internal static readonly ErrorText ExpectedUnknown = ScfdErrorText.Of("processing.expected_unknown",
        en: "Expected answers start empty or current.",
        ru: "Для ожидаемых ответов укажите empty или current.",
        uz: "Kutilgan javoblar uchun empty yoki current ni ko'rsating.");

    /// <summary>Holds the text for a re-run with no scope or more than one.</summary>
    internal static readonly ErrorText ScopeAmbiguous = ScfdErrorText.Of("processing.scope_ambiguous",
        en: "Name posts, list sources or pick all sources: exactly one scope.",
        ru: "Выберите что-то одно: назовите публикации, перечислите источники или возьмите все источники.",
        uz: "Bittasini tanlang: postlarni ko'rsating, manbalarni sanab bering yoki barcha manbalarni oling.");

    /// <summary>Holds the text for a re-run naming more posts than one takes.</summary>
    internal static readonly ErrorText TooManyPosts = ScfdErrorText.Of("processing.too_many_posts",
        en: "Name at most {MaxCount} posts.",
        ru: "Укажите не больше {MaxCount, plural, one {# публикации} few {# публикаций} many {# публикаций} other {# публикации}}.",
        uz: "Ko'pi bilan {MaxCount} ta post ko'rsating.");

    /// <summary>Holds the text for a re-run of an unknown use case.</summary>
    internal static readonly ErrorText UseCasesUnknown = ScfdErrorText.Of("processing.use_cases_unknown",
        en: "The use cases are {UseCases}.",
        ru: "Доступные задачи ИИ: {UseCases}.",
        uz: "Mavjud AI vazifalari: {UseCases}.");

    /// <summary>Holds the text for a prompt version below one.</summary>
    internal static readonly ErrorText PromptVersionNotPositive = ScfdErrorText.Of("processing.prompt_version_not_positive",
        en: "The prompt version is positive.",
        ru: "Версия промпта должна быть целым числом больше нуля.",
        uz: "Prompt versiyasi noldan katta butun son bo'lishi kerak.");
}
