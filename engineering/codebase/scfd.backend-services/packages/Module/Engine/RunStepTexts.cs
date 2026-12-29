using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds what a run and its steps say about how they went.</summary>
internal static class RunStepTexts
{
    /// <summary>Holds the text for two sentences said one after the other.</summary>
    internal static readonly ErrorText Pair = ScfdErrorText.Of("runs.sentence_pair",
        en: "{first} {second}",
        ru: "{first} {second}",
        uz: "{first} {second}");

    /// <summary>Holds the text for an attempt whose worker stopped renewing its lease.</summary>
    internal static readonly ErrorText LeaseExpired = ScfdErrorText.Of("steps.lease_expired",
        en: "Worker lease expired.",
        ru: "Обработчик заданий не ответил вовремя.",
        uz: "Bajaruvchi o'z vaqtida javob bermadi.");

    /// <summary>Holds the text for an attempt its run's cancellation ended.</summary>
    internal static readonly ErrorText RunCancelled = ScfdErrorText.Of("steps.run_cancelled",
        en: "Run cancelled",
        ru: "Запуск отменён",
        uz: "Ishga tushirish bekor qilindi");

    /// <summary>Holds the text for an attempt its run's end left open.</summary>
    internal static readonly ErrorText RunEnded = ScfdErrorText.Of("steps.run_ended",
        en: "Run ended.",
        ru: "Запуск завершён.",
        uz: "Ishga tushirish tugadi.");

    /// <summary>Holds the text for a run that reached a limit.</summary>
    internal static readonly ErrorText LimitReached = ScfdErrorText.Of("runs.limit_reached",
        en: "Run limit reached.",
        ru: "Достигнут лимит запуска.",
        uz: "Ishga tushirish limitiga yetildi.");

    /// <summary>Holds the text for a run that waits for its provider.</summary>
    internal static readonly ErrorText CooldownPaused = ScfdErrorText.Of("runs.cooldown_paused",
        en: "Capture resumes after the provider cooldown.",
        ru: "Сбор продолжится после паузы, которую требует провайдер.",
        uz: "Yig'ish provayder talab qilgan tanaffusdan keyin davom etadi.");

    /// <summary>Holds the text for an item claimed too often without an end.</summary>
    internal static readonly ErrorText ClaimedOut = ScfdErrorText.Of("steps.claimed_out",
        en: "The item was claimed {count} times without finishing; it is not claimed again.",
        ru: "Задание брали в работу {count, plural, one {# раз} few {# раза} many {# раз} other {# раза}}, но оно не завершилось; больше его брать не будут.",
        uz: "Ish {count} marta olindi, lekin tugamadi; u boshqa olinmaydi.");

    /// <summary>Holds the text for a run's stored settings that do not read.</summary>
    internal static readonly ErrorText SettingsUnreadable = ScfdErrorText.Of("runs.settings_unreadable",
        en: "The run's frozen settings could not be read ({exception}).",
        ru: "Не удалось прочитать сохранённые настройки запуска ({exception}).",
        uz: "Ishga tushirishning saqlangan sozlamalarini o'qib bo'lmadi ({exception}).");

    /// <summary>Holds the text for a member of a run's stored settings that does not read.</summary>
    internal static readonly ErrorText SettingsUnreadableAt = ScfdErrorText.Of("runs.settings_unreadable_at",
        en: "The run's frozen settings could not be read ({exception} at {path}).",
        ru: "Не удалось прочитать сохранённые настройки запуска ({exception}, место {path}).",
        uz: "Ishga tushirishning saqlangan sozlamalarini o'qib bo'lmadi ({exception}, joyi {path}).");

    /// <summary>Holds the text for a run's stored settings with a part missing.</summary>
    internal static readonly ErrorText SettingsIncomplete = ScfdErrorText.Of("runs.settings_incomplete",
        en: "The run's frozen settings could not be read (the document is incomplete).",
        ru: "Не удалось прочитать сохранённые настройки запуска (документ неполный).",
        uz: "Ishga tushirishning saqlangan sozlamalarini o'qib bo'lmadi (hujjat to'liq emas).");

    /// <summary>Holds the text for an item's stored plan that does not read.</summary>
    internal static readonly ErrorText PlanUnreadable = ScfdErrorText.Of("steps.plan_unreadable",
        en: "The item's step plan could not be read ({exception}).",
        ru: "Не удалось прочитать план шага ({exception}).",
        uz: "Qadam rejasini o'qib bo'lmadi ({exception}).");

    /// <summary>Holds the text for a member of an item's stored plan that does not read.</summary>
    internal static readonly ErrorText PlanUnreadableAt = ScfdErrorText.Of("steps.plan_unreadable_at",
        en: "The item's step plan could not be read ({exception} at {path}).",
        ru: "Не удалось прочитать план шага ({exception}, место {path}).",
        uz: "Qadam rejasini o'qib bo'lmadi ({exception}, joyi {path}).");

    /// <summary>Holds the text for an item's stored plan with a part missing.</summary>
    internal static readonly ErrorText PlanIncomplete = ScfdErrorText.Of("steps.plan_incomplete",
        en: "The item's step plan could not be read (the document is incomplete).",
        ru: "Не удалось прочитать план шага (документ неполный).",
        uz: "Qadam rejasini o'qib bo'lmadi (hujjat to'liq emas).");

    /// <summary>Holds the text for a link another run checked first.</summary>
    internal static readonly ErrorText LinkCheckedSince = ScfdErrorText.Of("steps.link_checked_since",
        en: "The link was checked after this item was queued; nothing was requested.",
        ru: "Ссылку проверили после постановки этого задания в очередь; запросов не было.",
        uz: "Havola bu ish navbatga qo'yilgandan keyin tekshirilgan; so'rov yuborilmadi.");

    /// <summary>Holds the text for a listing another run took over.</summary>
    internal static readonly ErrorText ListingTakenOver = ScfdErrorText.Of("steps.listing_taken_over",
        en: "Another run took this listing over; nothing was requested.",
        ru: "Эту публикацию забрал другой запуск; запросов не было.",
        uz: "Bu postni boshqa ishga tushirish oldi; so'rov yuborilmadi.");

    /// <summary>Holds the text for a step this host has no code for.</summary>
    internal static readonly ErrorText BrokerMissing = ScfdErrorText.Of("steps.broker_missing",
        en: "No broker is registered for the frozen step.",
        ru: "На этом сервере некому выполнить сохранённый шаг: его исполнитель не подключён.",
        uz: "Bu serverda saqlangan qadamni bajaradigan ijrochi ulanmagan.");

    /// <summary>Holds the text for a step that needs a browser no host has.</summary>
    internal static readonly ErrorText RendererMissing = ScfdErrorText.Of("steps.renderer_missing",
        en: "No browser renderer is registered.",
        ru: "Браузер для отображения страниц не подключён.",
        uz: "Sahifalarni ochadigan brauzer ulanmagan.");

    /// <summary>Holds the text for a page that needs a browser no host has.</summary>
    internal static readonly ErrorText RendererUnbound = ScfdErrorText.Of("steps.renderer_unbound",
        en: "This page needs the unbound browser renderer.",
        ru: "Для этой страницы нужен браузер, а он не подключён.",
        uz: "Bu sahifaga brauzer kerak, u esa ulanmagan.");

    /// <summary>Holds the text for a listing whose page gave nothing to store.</summary>
    internal static readonly ErrorText CaptureMissing = ScfdErrorText.Of("steps.capture_missing",
        en: "The listing did not yield a capture.",
        ru: "Из публикации не удалось получить снимок.",
        uz: "Postdan nusxa olinmadi.");

    /// <summary>Holds the text for a step that took too long.</summary>
    internal static readonly ErrorText StepTimedOut = ScfdErrorText.Of("steps.timed_out",
        en: "The step exceeded its claim time budget.",
        ru: "Шаг превысил отведённое время.",
        uz: "Qadam ajratilgan vaqtdan oshib ketdi.");

    /// <summary>Holds the text for a step that failed on its content.</summary>
    internal static readonly ErrorText StepUnreadable = ScfdErrorText.Of("steps.unreadable",
        en: "The step could not read its content. See the host log.",
        ru: "Шаг не смог прочитать содержимое. Подробности — в журнале сервера.",
        uz: "Qadam mazmunni o'qiy olmadi. Tafsilotlar server jurnalida.");

    /// <summary>Holds the text for a processing step that took too long.</summary>
    internal static readonly ErrorText ProcessingTimedOut = ScfdErrorText.Of("steps.processing_timed_out",
        en: "Processing exceeded the claim time budget.",
        ru: "Обработка превысила отведённое время.",
        uz: "Qayta ishlash ajratilgan vaqtdan oshib ketdi.");

    /// <summary>Holds the text for a processing result that does not read.</summary>
    internal static readonly ErrorText ProcessingUnreadable = ScfdErrorText.Of("steps.processing_unreadable",
        en: "The processing result could not be read ({exception}).",
        ru: "Не удалось прочитать результат обработки ({exception}).",
        uz: "Qayta ishlash natijasini o'qib bo'lmadi ({exception}).");

    /// <summary>Holds the text for data the database refused.</summary>
    internal static readonly ErrorText DataRejected = ScfdErrorText.Of("steps.data_rejected",
        en: "The store rejected the data ({exception}).",
        ru: "База данных не приняла данные ({exception}).",
        uz: "Ma'lumotlar bazasi ma'lumotlarni qabul qilmadi ({exception}).");

    /// <summary>Holds the text for a detail found gone.</summary>
    internal static readonly ErrorText MarkedGone = ScfdErrorText.Of("steps.marked_gone",
        en: "Marked the detail as gone.",
        ru: "Публикация отмечена как удалённая.",
        uz: "Post o'chirilgan deb belgilandi.");

    /// <summary>Holds the text for a result a full run did not save.</summary>
    internal static readonly ErrorText LimitBeforeSaving = ScfdErrorText.Of("steps.limit_before_saving",
        en: "The run reached its limit before saving.",
        ru: "Запуск достиг лимита раньше, чем данные сохранились.",
        uz: "Ishga tushirish ma'lumotlar saqlanishidan oldin limitga yetdi.");

    /// <summary>Holds the text for the captures the store refused.</summary>
    internal static readonly ErrorText CapturesRefused = ScfdErrorText.Of("steps.captures_refused",
        en: "Refused {count}: {captures}.",
        ru: "Отклонено снимков — {count}: {captures}.",
        uz: "{count} ta nusxa rad etildi: {captures}.");

    /// <summary>Holds the text for an operation its step's end cut short.</summary>
    internal static readonly ErrorText OperationInterrupted = ScfdErrorText.Of("steps.operation_interrupted",
        en: "The operation was interrupted.",
        ru: "Операция прервана.",
        uz: "Amal uzilib qoldi.");

    /// <summary>Holds the text for an operation its attempt left open.</summary>
    internal static readonly ErrorText OperationLeftOpen = ScfdErrorText.Of("steps.operation_left_open",
        en: "The attempt ended during this operation.",
        ru: "Попытка закончилась во время этой операции.",
        uz: "Urinish shu amal vaqtida tugadi.");

    /// <summary>Holds the text for a document that is no JSON from a place on.</summary>
    internal static readonly ErrorText JsonInvalidAt = ScfdErrorText.Of("steps.json_invalid_at",
        en: "Invalid JSON at line {line}, byte {offset}.",
        ru: "Неверный JSON: строка {line}, байт {offset}.",
        uz: "JSON noto'g'ri: {line}-qator, {offset}-bayt.");

    /// <summary>Holds the text for a document of another shape.</summary>
    internal static readonly ErrorText JsonShapeWrong = ScfdErrorText.Of("steps.json_shape_wrong",
        en: "The JSON did not match the expected shape.",
        ru: "JSON не соответствует ожидаемой структуре.",
        uz: "JSON kutilgan tuzilishga mos kelmadi.");

    /// <summary>Holds the text for a source that is not registered any more.</summary>
    internal static readonly ErrorText SourceMissing = ScfdErrorText.Of("steps.source_missing",
        en: "The source is unavailable.",
        ru: "Источник недоступен.",
        uz: "Manba mavjud emas.");

    /// <summary>Holds the text for a capture a newer one replaced.</summary>
    internal static readonly ErrorText CaptureOutdated = ScfdErrorText.Of("steps.capture_outdated",
        en: "The source has a newer capture.",
        ru: "У источника есть более новый снимок.",
        uz: "Manbada yangiroq nusxa bor.");
}
