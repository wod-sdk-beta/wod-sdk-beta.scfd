using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Holds the error texts of the subject reads and corrections.</summary>
public static class SubjectErrorTexts
{
    /// <summary>Holds the text for an unknown subject.</summary>
    public static readonly ErrorText NotFound = ScfdErrorText.Of("subjects.not_found",
        en: "No subject has the id {subjectId}.",
        ru: "Объект с идентификатором {subjectId} не найден.",
        uz: "{subjectId} identifikatorli obyekt topilmadi.");

    /// <summary>Holds the text for an unknown subject the sentence does not name.</summary>
    public static readonly ErrorText NotFoundUnnamed = ScfdErrorText.Of("subjects.not_found_unnamed",
        en: "Subject not found.",
        ru: "Объект не найден.",
        uz: "Obyekt topilmadi.");

    /// <summary>Holds the text for a cursor that is malformed or of another list.</summary>
    public static readonly ErrorText CursorInvalid = ScfdErrorText.Of("subjects.cursor_invalid",
        en: "The cursor is malformed or belongs to a different feed or subject.",
        ru: "Курсор повреждён или относится к другой ленте или другому объекту.",
        uz: "Kursor buzilgan yoki boshqa lenta yoxud obyektga tegishli.");

    /// <summary>Holds the text for a cursor sent with a search by name.</summary>
    public static readonly ErrorText CursorWithQuery = ScfdErrorText.Of("subjects.cursor_with_query",
        en: "A search by name has one page and takes no cursor.",
        ru: "У поиска по названию одна страница, курсор для него не нужен.",
        uz: "Nom bo'yicha qidiruv bitta sahifadan iborat, unga kursor kerak emas.");

    /// <summary>Holds the text for an unknown subject type.</summary>
    public static readonly ErrorText TypeUnknown = ScfdErrorText.Of("subjects.type_unknown",
        en: "The type is event or listing.",
        ru: "Тип может быть event или listing.",
        uz: "Tur event yoki listing bo'lishi mumkin.");

    /// <summary>Holds the text for an unknown relation role.</summary>
    public static readonly ErrorText RoleUnknown = ScfdErrorText.Of("subjects.role_unknown",
        en: "The role is one of {Roles}.",
        ru: "Роль должна быть одной из: {Roles}.",
        uz: "Rol quyidagilardan biri bo'lishi kerak: {Roles}.");

    /// <summary>Holds the text for a search text of a wrong length.</summary>
    public static readonly ErrorText QueryLength = ScfdErrorText.Of("subjects.query_length",
        en: "The query must be 1 to {MaxLength} characters.",
        ru: "Запрос должен быть длиной от 1 до {MaxLength, plural, one {# символа} few {# символов} many {# символов} other {# символа}}.",
        uz: "So'rov 1 tadan {MaxLength} tagacha belgidan iborat bo'lishi kerak.");

    /// <summary>Holds the text for a year outside its bounds.</summary>
    public static readonly ErrorText YearOutOfRange = ScfdErrorText.Of("subjects.year_out_of_range",
        en: "The year must be between {From} and {To}.",
        ru: "Год должен быть от {From} до {To}.",
        uz: "Yil {From} dan {To} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a domain that is no taxonomy key.</summary>
    public static readonly ErrorText DomainMalformed = ScfdErrorText.Of("subjects.domain_malformed",
        en: "The domain is a taxonomy key such as style-fashion.",
        ru: "Категорию указывают ключом, например style-fashion.",
        uz: "Turkum kalit bilan ko'rsatiladi, masalan style-fashion.");

    /// <summary>Holds the text for a calendar without its window.</summary>
    public static readonly ErrorText CalendarDaysMissing = ScfdErrorText.Of("subjects.calendar_days_missing",
        en: "The calendar takes from and to, as yyyy-MM-dd.",
        ru: "Для календаря укажите from и to в формате yyyy-MM-dd.",
        uz: "Taqvim uchun from va to qiymatlarini yyyy-MM-dd ko'rinishida kiriting.");

    /// <summary>Holds the text for a calendar window that ends before it starts.</summary>
    public static readonly ErrorText CalendarReversed = ScfdErrorText.Of("subjects.calendar_reversed",
        en: "The window's last day must not come before its first.",
        ru: "Последний день периода не может быть раньше первого.",
        uz: "Davrning oxirgi kuni birinchi kunidan oldin bo'lishi mumkin emas.");

    /// <summary>Holds the text for a calendar window that is too long.</summary>
    public static readonly ErrorText CalendarTooLong = ScfdErrorText.Of("subjects.calendar_too_long",
        en: "The window spans at most {MaxDays} days after its first day.",
        ru: "Период должен заканчиваться не позже чем через {MaxDays, plural, one {# день} few {# дня} many {# дней} other {# дня}} после первого дня.",
        uz: "Davr birinchi kundan keyin ko'pi bilan {MaxDays} kun davom etishi mumkin.");

    /// <summary>Holds the text for a backfill on a host that resolves no subjects.</summary>
    public static readonly ErrorText ResolutionDisabled = ScfdErrorText.Of("subjects.resolution_disabled",
        en: "Enable Scfd:Subjects:Enabled so the worker resolves what a backfill queues.",
        ru: "Включите Scfd:Subjects:Enabled, чтобы обработчик заданий разобрал публикации, которые догрузка ставит в очередь.",
        uz: "Scfd:Subjects:Enabled ni yoqing, shunda bajaruvchi to'ldirish navbatga qo'ygan postlarni ko'rib chiqadi.");

    /// <summary>Holds the text for a subject merged into itself.</summary>
    public static readonly ErrorText MergeSelf = ScfdErrorText.Of("subjects.merge_self",
        en: "A subject cannot merge into itself.",
        ru: "Объект нельзя объединить с самим собой.",
        uz: "Obyektni o'zi bilan birlashtirib bo'lmaydi.");

    /// <summary>Holds the text for a subject kept apart from itself.</summary>
    public static readonly ErrorText SplitSelf = ScfdErrorText.Of("subjects.split_self",
        en: "A subject cannot be kept apart from itself.",
        ru: "Объект нельзя отделить от самого себя.",
        uz: "Obyektni o'zidan ajratib bo'lmaydi.");

    /// <summary>Holds the text for a merge of two subject types.</summary>
    public static readonly ErrorText TypesDiffer = ScfdErrorText.Of("subjects.types_differ",
        en: "Only subjects of one type merge.",
        ru: "Объединяются только объекты одного типа.",
        uz: "Faqat bir turdagi obyektlar birlashtiriladi.");

    /// <summary>Holds the text for a merge of a pair that stays apart.</summary>
    public static readonly ErrorText KeptApart = ScfdErrorText.Of("subjects.kept_apart",
        en: "The subjects are kept apart.",
        ru: "Эти объекты помечены как разные.",
        uz: "Bu obyektlar alohida deb belgilangan.");

    /// <summary>Holds the text for a post that changed since its resolution was queued.</summary>
    public static readonly ErrorText PostContentMoved = ScfdErrorText.Of("subjects.post_content_moved",
        en: "The post's content moved on since it was queued.",
        ru: "Пока публикация ждала в очереди, её содержимое изменилось.",
        uz: "Post navbatda turganida mazmuni o'zgargan.");

    /// <summary>Holds the text for a post not extracted yet.</summary>
    public static readonly ErrorText PostNotExtracted = ScfdErrorText.Of("subjects.post_not_extracted",
        en: "Extract the post first: its current title and text have no done extraction answer.",
        ru: "Сначала извлеките данные из публикации: для её текущих заголовка и текста готового ответа нет.",
        uz: "Avval postdan ma'lumotlarni ajrating: joriy sarlavhasi va matni uchun tayyor javob yo'q.");

    /// <summary>Holds the text for a pair of which one subject is unknown.</summary>
    public static readonly ErrorText PairNotFound = ScfdErrorText.Of("subjects.pair_not_found",
        en: "Both subjects must exist.",
        ru: "Оба объекта должны существовать.",
        uz: "Ikkala obyekt ham mavjud bo'lishi kerak.");

    /// <summary>Holds the text for a merge or split of a merged subject.</summary>
    public static readonly ErrorText AlreadyMerged = ScfdErrorText.Of("subjects.already_merged",
        en: "A merged subject takes no further merge or split.",
        ru: "Объединённый объект больше нельзя объединять или разделять.",
        uz: "Birlashtirilgan obyektni boshqa birlashtirib ham, ajratib ham bo'lmaydi.");
}
