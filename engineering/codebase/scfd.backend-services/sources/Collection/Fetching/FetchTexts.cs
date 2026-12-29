using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds what a fetch says when it ends without a page.</summary>
internal static class FetchTexts
{
    /// <summary>Holds the text for a page the run had no request left for.</summary>
    internal static readonly ErrorText BudgetSpent = CollectionText.Of("fetches.budget_spent",
        en: "The request budget was spent before the page was read.",
        ru: "Лимит запросов исчерпан раньше, чем страница была прочитана.",
        uz: "Sahifa o'qilishidan oldin so'rovlar limiti tugadi.");

    /// <summary>Holds the text for a route that does not reach the address.</summary>
    internal static readonly ErrorText RouteForbidden = CollectionText.Of("fetches.route_forbidden",
        en: "Configured route does not allow the destination.",
        ru: "Настроенный маршрут не допускает этот адрес.",
        uz: "Sozlangan yo'nalish bu manzilga ruxsat bermaydi.");

    /// <summary>Holds the text for a host whose pace does not fit one fetch.</summary>
    internal static readonly ErrorText PaceTooSlow = CollectionText.Of("fetches.pace_too_slow",
        en: "The host's pace is too slow to finish this read in one fetch.",
        ru: "Темп хоста слишком низкий, чтобы закончить чтение за один запрос.",
        uz: "Xost sur'ati bu o'qishni bitta so'rovda tugatish uchun juda past.");

    /// <summary>Holds the text for a host whose robots.txt did not answer.</summary>
    internal static readonly ErrorText RobotsSilent = CollectionText.Of("fetches.robots_no_answer",
        en: "The host's robots.txt did not answer.",
        ru: "Хост не ответил на запрос robots.txt.",
        uz: "Xost robots.txt so'roviga javob bermadi.");

    /// <summary>Holds the text for a fetch that took too long.</summary>
    internal static readonly ErrorText DeadlineExpired = CollectionText.Of("fetches.deadline_expired",
        en: "Direct fetch deadline expired.",
        ru: "Время прямого запроса истекло.",
        uz: "To'g'ridan-to'g'ri so'rov vaqti tugadi.");

    /// <summary>Holds the text for a connection that failed.</summary>
    internal static readonly ErrorText ConnectionFailed = CollectionText.Of("fetches.connection_failed",
        en: "Direct connection failed.",
        ru: "Прямое соединение не удалось.",
        uz: "To'g'ridan-to'g'ri ulanish amalga oshmadi.");

    /// <summary>Holds the text for robots rules that cannot be read now.</summary>
    internal static readonly ErrorText RobotsUnavailable = CollectionText.Of("fetches.robots_unavailable",
        en: "Robots policy is temporarily unavailable.",
        ru: "Правила robots.txt временно недоступны.",
        uz: "robots.txt qoidalari vaqtincha mavjud emas.");

    /// <summary>Holds the text for a path the robots rules close.</summary>
    internal static readonly ErrorText RobotsDisallowed = CollectionText.Of("fetches.robots_disallowed",
        en: "Host robots policy disallows this path.",
        ru: "Правила robots.txt хоста запрещают этот путь.",
        uz: "Xostning robots.txt qoidalari bu yo'lni taqiqlaydi.");

    /// <summary>Holds the text for a robots request sent to another host.</summary>
    internal static readonly ErrorText RobotsLeftHost = CollectionText.Of("fetches.robots_left_host",
        en: "Robots redirect left the source host.",
        ru: "Перенаправление при запросе robots.txt увело с хоста источника.",
        uz: "robots.txt so'rovi manba xostidan tashqariga yo'naltirildi.");

    /// <summary>Holds the text for a robots request the host refused.</summary>
    internal static readonly ErrorText RobotsRefused = CollectionText.Of("fetches.robots_refused",
        en: "Robots request was refused.",
        ru: "Хост отклонил запрос robots.txt.",
        uz: "Xost robots.txt so'rovini rad etdi.");

    /// <summary>Holds the text for a body the fetcher cannot decode.</summary>
    internal static readonly ErrorText EncodingUnreadable = CollectionText.Of("fetches.encoding_unreadable",
        en: "The response used a content encoding the fetcher cannot decode, or its encoded body was corrupt.",
        ru: "Ответ сжат неподдерживаемым способом, или его сжатое содержимое повреждено.",
        uz: "Javob qo'llab-quvvatlanmaydigan usulda siqilgan yoki uning siqilgan mazmuni buzilgan.");

    /// <summary>Holds the text for a read that is no web page.</summary>
    internal static readonly ErrorText ReadUnsupported = CollectionText.Of("fetches.read_unsupported",
        en: "Only absolute HTTP(S) page reads are supported.",
        ru: "Читаются только страницы с полным адресом HTTP(S).",
        uz: "Faqat to'liq HTTP(S) manzilli sahifalar o'qiladi.");

    /// <summary>Holds the text for a page the source does not permit.</summary>
    internal static readonly ErrorText PageNotPermitted = CollectionText.Of("fetches.page_not_permitted",
        en: "The source does not permit this page route.",
        ru: "Источник не разрешает читать такие страницы.",
        uz: "Manba bu turdagi sahifani o'qishga ruxsat bermaydi.");

    /// <summary>Holds the text for a route or session that is not there.</summary>
    internal static readonly ErrorText RouteUnavailable = CollectionText.Of("fetches.route_unavailable",
        en: "The configured route or session is unavailable. Check its provider settings.",
        ru: "Настроенный маршрут или сеанс недоступен. Проверьте настройки провайдера.",
        uz: "Sozlangan yo'nalish yoki seans mavjud emas. Provayder sozlamalarini tekshiring.");

    /// <summary>Holds the text for an address outside the public network.</summary>
    internal static readonly ErrorText AddressNotPublic = CollectionText.Of("fetches.address_not_public",
        en: "Destination failed the public-network policy.",
        ru: "Адрес не относится к публичной сети.",
        uz: "Bu internetdagi ochiq manzil emas.");

    /// <summary>Holds the text for a response over the byte limit.</summary>
    internal static readonly ErrorText BodyTooLarge = CollectionText.Of("fetches.body_too_large",
        en: "Response exceeded the configured byte limit.",
        ru: "Ответ больше заданного лимита в байтах.",
        uz: "Javob belgilangan bayt limitidan oshdi.");

    /// <summary>Holds the text for a redirect that is not followed.</summary>
    internal static readonly ErrorText RedirectRefused = CollectionText.Of("fetches.redirect_refused",
        en: "Redirect left the source host or violated its transport policy.",
        ru: "Перенаправление увело с хоста источника или нарушило правила соединения.",
        uz: "Qayta yo'naltirish manba xostidan tashqariga olib chiqdi yoki ulanish qoidasini buzdi.");

    /// <summary>Holds the text for a page put off for the host's pace.</summary>
    internal static readonly ErrorText NotAsked = CollectionText.Of("fetches.not_asked",
        en: "The host's next start is too far off; the page was not requested.",
        ru: "Следующее обращение к хосту возможно нескоро; страница не запрашивалась.",
        uz: "Xostga keyingi murojaatgacha hali uzoq; sahifa so'ralmadi.");

    /// <summary>Holds the text for a host that is still paused.</summary>
    internal static readonly ErrorText HostPaused = CollectionText.Of("fetches.host_paused",
        en: "Host remains paused after its previous response.",
        ru: "Хост всё ещё приостановлен после предыдущего ответа.",
        uz: "Xost oldingi javobdan keyin hali to'xtatib turilgan.");

    /// <summary>Holds the text for a rendered read that left the host.</summary>
    internal static readonly ErrorText LeftHost = CollectionText.Of("fetches.left_host",
        en: "The read left the source host.",
        ru: "Чтение ушло с хоста источника.",
        uz: "O'qish manba xostidan tashqariga chiqdi.");
}
