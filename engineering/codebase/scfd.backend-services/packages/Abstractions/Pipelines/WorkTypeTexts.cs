using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the name of each work kind, as an argument of another text.</summary>
public static class WorkTypeTexts
{
    /// <summary>Holds the name of capture.</summary>
    public static readonly ErrorText Capture = ScfdErrorText.Of("work_types.capture", en: "capture", ru: "Полный сбор", uz: "To'liq yig'ish");

    /// <summary>Holds the name of the preview stage.</summary>
    public static readonly ErrorText PostPreviewCapture = ScfdErrorText.Of("work_types.post_preview_capture",
        en: "Post Preview Capture", ru: "Сбор карточек", uz: "Kartochkalarni yig'ish");

    /// <summary>Holds the name of the follow-up stage.</summary>
    public static readonly ErrorText PostFollowUpCapture = ScfdErrorText.Of("work_types.post_follow_up_capture",
        en: "Post FollowUp Capture", ru: "Сбор подробностей", uz: "Tafsilotlarni yig'ish");

    /// <summary>Holds the name of the processing stage.</summary>
    public static readonly ErrorText PostContentProcessing = ScfdErrorText.Of("work_types.post_content_processing",
        en: "Post Content Processing", ru: "Обработка содержимого", uz: "Mazmunni qayta ishlash");

    /// <summary>Holds the name of refresh.</summary>
    public static readonly ErrorText Refresh = ScfdErrorText.Of("work_types.refresh", en: "refresh", ru: "Обновление", uz: "Yangilash");

    /// <summary>Holds the name of the link check.</summary>
    public static readonly ErrorText Check = ScfdErrorText.Of("work_types.check", en: "check", ru: "Проверка", uz: "Tekshiruv");

    /// <summary>Holds the name of the metrics read.</summary>
    public static readonly ErrorText Metrics = ScfdErrorText.Of("work_types.metrics", en: "metrics", ru: "Показатели", uz: "Ko'rsatkichlar");

    /// <summary>Holds the name of the full sweep.</summary>
    public static readonly ErrorText Sweep = ScfdErrorText.Of("work_types.sweep", en: "sweep", ru: "Обход", uz: "Aylanib chiqish");

    /// <summary>Holds the name of a pasted link's read.</summary>
    public static readonly ErrorText Link = ScfdErrorText.Of("work_types.link", en: "link", ru: "Сбор по ссылке", uz: "Havola bo'yicha yig'ish");

    /// <summary>Holds the name of a handed-over capture's intake.</summary>
    public static readonly ErrorText Intake = ScfdErrorText.Of("work_types.intake", en: "intake", ru: "Приём", uz: "Qabul");

    /// <summary>Returns the name of a work kind.</summary>
    /// <param name="type">The work kind.</param>
    public static ErrorText Of(WorkType type) => type switch
    {
        WorkType.Capture => Capture,
        WorkType.PostPreviewCapture => PostPreviewCapture,
        WorkType.PostFollowUpCapture => PostFollowUpCapture,
        WorkType.PostContentProcessing => PostContentProcessing,
        WorkType.Refresh => Refresh,
        WorkType.Check => Check,
        WorkType.Metrics => Metrics,
        WorkType.Sweep => Sweep,
        WorkType.Link => Link,
        WorkType.Intake => Intake,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "The work kind has no name."),
    };
}
