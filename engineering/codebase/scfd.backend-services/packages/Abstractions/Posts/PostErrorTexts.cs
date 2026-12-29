using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds the texts of the post, capture, observation and merge errors.</summary>
public static class PostErrorTexts
{
    /// <summary>Holds the text for an unknown post.</summary>
    public static readonly ErrorText NotFound = ScfdErrorText.Of("posts.not_found",
        en: "Post not found.",
        ru: "Публикация не найдена.",
        uz: "Post topilmadi.");

    /// <summary>Holds the text for a capture of an unknown source.</summary>
    public static readonly ErrorText SourceNotFound = ScfdErrorText.Of("posts.source_not_found",
        en: "Source not found.",
        ru: "Источник не найден.",
        uz: "Manba topilmadi.");

    /// <summary>Holds the text for a capture whose run is of another source.</summary>
    public static readonly ErrorText CaptureRunForeign = ScfdErrorText.Of("posts.capture_run_foreign",
        en: "The capture's run must belong to its source.",
        ru: "Запуск, в котором сделан снимок, должен относиться к тому же источнику.",
        uz: "Nusxa olingan ishga tushirish shu manbaga tegishli bo'lishi kerak.");

    /// <summary>Holds the text for an observation whose run is of another source.</summary>
    public static readonly ErrorText ObservationRunForeign = ScfdErrorText.Of("posts.observation_run_foreign",
        en: "The observation's run must belong to its source.",
        ru: "Запуск, в котором сделана проверка, должен относиться к тому же источнику.",
        uz: "Tekshiruv qilingan ishga tushirish shu manbaga tegishli bo'lishi kerak.");

    /// <summary>Holds the text for an observation of a link the source has not seen.</summary>
    public static readonly ErrorText LinkNotFound = ScfdErrorText.Of("posts.link_not_found",
        en: "Link not found in the source.",
        ru: "У этого источника нет такой ссылки.",
        uz: "Manbada bunday havola topilmadi.");

    /// <summary>Holds the text for a capture time that is not in UTC.</summary>
    public static readonly ErrorText CapturedAtNotUtc = ScfdErrorText.Of("posts.captured_at_not_utc",
        en: "CapturedAtUtc must use UTC.",
        ru: "Укажите CapturedAtUtc в UTC.",
        uz: "CapturedAtUtc qiymatini UTC vaqtida kiriting.");

    /// <summary>Holds the text for a capture dated too far ahead of the store's clock.</summary>
    public static readonly ErrorText CapturedAtAhead = ScfdErrorText.Of("posts.captured_at_ahead",
        en: "CapturedAtUtc is more than {Minutes} minutes ahead of the store's clock.",
        ru: "Время CapturedAtUtc опережает часы базы данных больше чем на {Minutes, plural, one {# минуту} few {# минуты} many {# минут} other {# минуты}}.",
        uz: "CapturedAtUtc ma'lumotlar bazasi soatidan {Minutes} daqiqadan ko'proq oldinda.");

    /// <summary>Holds the text for an observation time that is not in UTC.</summary>
    public static readonly ErrorText ObservedAtNotUtc = ScfdErrorText.Of("posts.observed_at_not_utc",
        en: "ObservedAtUtc must use UTC.",
        ru: "Укажите ObservedAtUtc в UTC.",
        uz: "ObservedAtUtc qiymatini UTC vaqtida kiriting.");

    /// <summary>Holds the text for an observation dated too far ahead of the store's clock.</summary>
    public static readonly ErrorText ObservedAtAhead = ScfdErrorText.Of("posts.observed_at_ahead",
        en: "ObservedAtUtc is more than {Minutes} minutes ahead of the store's clock.",
        ru: "Время ObservedAtUtc опережает часы базы данных больше чем на {Minutes, plural, one {# минуту} few {# минуты} many {# минут} other {# минуты}}.",
        uz: "ObservedAtUtc ma'lumotlar bazasi soatidan {Minutes} daqiqadan ko'proq oldinda.");

    /// <summary>Holds the text for a capture address that is not an absolute web address.</summary>
    public static readonly ErrorText UrlNotWeb = ScfdErrorText.Of("posts.url_not_web",
        en: "A capture requires absolute HTTP(S) URLs.",
        ru: "Для снимка нужны полные адреса HTTP(S).",
        uz: "Nusxa uchun to'liq HTTP(S) manzillari kerak.");

    /// <summary>Holds the text for a key its index cannot hold.</summary>
    public static readonly ErrorText KeyTooLong = ScfdErrorText.Of("posts.key_too_long",
        en: "The key is too long for its index: keep it within {MaxBytes} bytes.",
        ru: "Ключ слишком длинный для индекса: не больше {MaxBytes, plural, one {# байта} few {# байт} many {# байт} other {# байта}}.",
        uz: "Kalit indeks uchun juda uzun: ko'pi bilan {MaxBytes} bayt bo'lsin.");

    /// <summary>Holds the text for an observation whose reason the store does not take.</summary>
    public static readonly ErrorText ObservationReasonUnsupported = ScfdErrorText.Of("posts.observation_reason_unsupported",
        en: "The observation requires a supported reason.",
        ru: "Укажите одну из поддерживаемых причин проверки.",
        uz: "Tekshiruv uchun qo'llab-quvvatlanadigan sabablardan birini ko'rsating.");

    /// <summary>Holds the text for a listing field with a fixed set of values that holds a number or several names.</summary>
    public static readonly ErrorText ListingValueCombined = ScfdErrorText.Of("posts.listing_value_combined",
        en: "A listing field with a fixed set of values takes one name, not a number or a comma-separated list.",
        ru: "Поле объявления с набором значений принимает одно название, а не число и не список через запятую.",
        uz: "Qiymatlari belgilangan e'lon maydoni bitta nom qabul qiladi, son yoki vergul bilan ajratilgan ro'yxatni emas.");

    /// <summary>Holds the text for a merge of a post into itself.</summary>
    public static readonly ErrorText MergeSamePost = ScfdErrorText.Of("post_merges.same_post",
        en: "A post cannot merge into itself.",
        ru: "Публикацию нельзя объединить с самой собой.",
        uz: "Postni o'zi bilan birlashtirib bo'lmaydi.");

    /// <summary>Holds the text for a merge that names a post the store does not hold.</summary>
    public static readonly ErrorText MergePostsNotFound = ScfdErrorText.Of("post_merges.posts_not_found",
        en: "Both posts must exist.",
        ru: "Обе публикации должны существовать.",
        uz: "Ikkala post ham mavjud bo'lishi kerak.");

    /// <summary>Holds the text for a merge of a post that is already merged.</summary>
    public static readonly ErrorText MergePostMerged = ScfdErrorText.Of("post_merges.post_merged",
        en: "A merged post must be unmerged before another merge.",
        ru: "Объединённую публикацию нужно сначала разъединить.",
        uz: "Birlashtirilgan postni yana birlashtirishdan oldin ajratish kerak.");

    /// <summary>Holds the text for a merge while a merge of one of the posts is in effect.</summary>
    public static readonly ErrorText MergeOpen = ScfdErrorText.Of("post_merges.merge_open",
        en: "Undo the existing merge before changing either post's membership again.",
        ru: "Сначала отмените существующее объединение: пока оно действует, объединять или разъединять эти публикации нельзя.",
        uz: "Avval mavjud birlashtirishni bekor qiling: u amalda ekan, bu postlarni birlashtirib ham, ajratib ham bo'lmaydi.");

    /// <summary>Holds the text for an unknown merge.</summary>
    public static readonly ErrorText MergeNotFound = ScfdErrorText.Of("post_merges.not_found",
        en: "Merge not found.",
        ru: "Объединение не найдено.",
        uz: "Birlashtirish topilmadi.");
}
