using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Recognizes generic refusals and interstitials without attempting to clear them.</summary>
public sealed partial class GenericChallengeDetector(IUtcClock clock) : IChallengeDetector
{
    private const int ShortPageLength = 2048;

    // What a gate never holds as much of: a page past one of these has something of its own to read.
    private const int ArticleTextLength = 1500;
    private const int ListingItems = 5;
    private const int ListingLinks = 8;

    private static readonly string[] GeoPhrases =
    [
        "not available in your country", "not available in your region", "not available in your location", "unavailable in your country",
        "unavailable in your region", "access from your country", "banned the country or region your IP address is in",
        "недоступен в вашей стране", "недоступен в вашем регионе", "недоступна в вашей стране", "недоступна в вашем регионе",
        "недоступно в вашей стране", "недоступно в вашем регионе",
    ];

    // The path segments of a sign-in page, without an extension.
    private static readonly HashSet<string> LoginSegments = new(StringComparer.OrdinalIgnoreCase)
    {
        "login", "log-in", "log_in", "signin", "sign-in", "sign_in", "auth", "sso", "wp-login", "kirish", "vhod",
    };

    /// <inheritdoc />
    public string Key => "generic";

    /// <inheritdoc />
    public ChallengeVerdict? Detect(ChallengeProbe probe)
    {
        ArgumentNullException.ThrowIfNull(probe);

        var retryAfter = ParseRetryAfter(probe.Headers, clock.UtcNow);

        if (probe.StatusCode == 429 || probe.StatusCode == 503 && retryAfter is not null)
            return Verdict(FetchOutcomeType.RateLimited, "http_throttled", retryAfter: retryAfter);

        string text = probe.Body;

        if (IsLoginRedirect(probe))
            return Verdict(FetchOutcomeType.LoginRequired, "login_redirect", ChallengeType.LoginWall, retryAfter);

        bool html = probe.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true
            || text.TrimStart().StartsWith('<');
        if (html)
        {
            if (Has(text, "cf-chl-", "/cdn-cgi/challenge-platform/")
                || IsWallPhrase(probe, Has(text, "challenge-form"), "Just a moment...", "Checking your browser"))
                return Verdict(FetchOutcomeType.Challenge, "javascript_interstitial", ChallengeType.JsInterstitial, retryAfter);
            if (Has(text, "cf_waitingroom", "You are now in line", "You are in the waiting room"))
                return Verdict(FetchOutcomeType.WaitingRoom, "waiting_room", ChallengeType.WaitingRoom, retryAfter);

            // Embedded widgets on an otherwise complete page are not proof of an interstitial.
            bool challengePage = Has(text, "verify you are human", "verify that you are human", "complete the captcha",
                "complete the security check", "captcha verification", "unusual traffic")
                || probe.StatusCode is 401 or 403 or 503;
            if (challengePage)
            {
                if (Has(text, "g-recaptcha", "recaptcha/api"))
                    return Verdict(FetchOutcomeType.Challenge, "recaptcha", ChallengeType.CaptchaRecaptcha, retryAfter);
                if (Has(text, "h-captcha", "hcaptcha.com"))
                    return Verdict(FetchOutcomeType.Challenge, "hcaptcha", ChallengeType.CaptchaHcaptcha, retryAfter);
                if (Has(text, "cf-turnstile", "challenges.cloudflare.com/turnstile"))
                    return Verdict(FetchOutcomeType.Challenge, "turnstile", ChallengeType.CaptchaTurnstile, retryAfter);
                if (Has(text, "geetest", "gt_captcha"))
                    return Verdict(FetchOutcomeType.Challenge, "geetest", ChallengeType.CaptchaGeetest, retryAfter);
                if (Has(text, "captcha", "verify you are human", "verify that you are human"))
                    return Verdict(FetchOutcomeType.Challenge, "human_verification", ChallengeType.CaptchaOther, retryAfter);
            }

            if (IsWallPhrase(probe, PasswordField().IsMatch(text), "sign in to continue", "log in to continue", "login required"))
                return Verdict(FetchOutcomeType.LoginRequired, "login_wall", ChallengeType.LoginWall, retryAfter);
        }

        if (HasCloudflareChallenge(probe.Headers))
            return Verdict(FetchOutcomeType.Challenge, "cloudflare_challenge", ChallengeType.JsInterstitial, retryAfter);
        // A missing page may carry the phrase in its script texts, so only a refusal or a short or titled page counts.
        if (probe.StatusCode is 403 or 451 or (>= 200 and < 300) && IsWallPhrase(probe, false, GeoPhrases))
            return Verdict(FetchOutcomeType.Blocked, "geo_block", ChallengeType.GeoBlock, retryAfter);
        if (probe.StatusCode == 451)
            return Verdict(FetchOutcomeType.Restricted, "legal_restriction", ChallengeType.LegalRestriction, retryAfter);
        // The question in place of a page is no content; it stops that page alone.
        if (html && probe.StatusCode is >= 200 and < 300 && IsGate(text))
            return Verdict(FetchOutcomeType.UnexpectedContent, "age_or_consent_gate", retryAfter: retryAfter);

        return probe.StatusCode is 401 or 403
            ? Verdict(FetchOutcomeType.Blocked, "http_refusal", retryAfter: retryAfter)
            : null;
    }

    // A redirect from a page to the site's sign-in page refuses the page that was asked for.
    private static bool IsLoginRedirect(ChallengeProbe probe)
    {
        return probe.RequestUri.AbsolutePath != probe.FinalUri.AbsolutePath && !HasLoginSegment(probe.RequestUri)
            && (HasLoginSegment(probe.FinalUri)
                || PasswordField().IsMatch(probe.Body)
                    && SignInTitle().IsMatch(TextOf(Title().Match(probe.Body).Value)));
    }

    private static bool HasLoginSegment(Uri uri)
    {
        return uri.AbsolutePath.Split('/')
            .Any(segment => LoginSegments.Contains(Path.GetFileNameWithoutExtension(segment)));
    }

    // On an answered page a phrase alone is content: a wall also has it in the title, shows its form or says little else.
    private static bool IsWallPhrase(
        ChallengeProbe probe,
        bool hasForm,
        params string[] phrases)
    {
        return Has(probe.Body, phrases) && (probe.StatusCode is < 200 or >= 300 || hasForm || probe.Body.Length < ShortPageLength
            || Has(Title().Match(probe.Body).Value, phrases));
    }

    // A gate is short or titled so, asks for an age or a consent, offers the answer and holds nothing else to read.
    private static bool IsGate(string body)
    {
        bool isTitled = GateQuestion().IsMatch(TextOf(Title().Match(body).Value));
        // The title counts for a long page only when the probe holds its end: past a cut may stand the content.
        bool isSmall = body.Length < ShortPageLength || isTitled && Has(body, "</body>", "</html>");

        if (!isSmall || !ConfirmControl().IsMatch(body) || ArticleOrData().IsMatch(body)
            || ListItem().Count(body) >= ListingItems || Link().Count(body) >= ListingLinks)
            return false;

        string text = TextOf(body);

        return text.Length < ArticleTextLength && (isTitled || GateQuestion().IsMatch(text));
    }

    private static string TextOf(string html)
    {
        return Spaces().Replace(WebUtility.HtmlDecode(Markup().Replace(html, " ")), " ").Trim();
    }

    // Where a title's part begins, and where it ends; a price or "free" after the end tells an entrance from a sign-in.
    private const string TitleStart = @"(?:^|[|·•:»–—-]\s*)";
    private const string TitleEnd = @"\s*(?:$|[|·•»–—-](?!\s*(?:свобод|бесплат|платн|bepul|tekin|free\b|\d[\d\s.,:]*(?:$|[|+₽$₸]|so.?m|сум|руб|тенге|uzs))))";

    // A title, or a part of it between separators, that asks to sign in; "вход" and "kirish" also name an entrance and its price.
    [GeneratedRegex(
        TitleStart + @"(?:please )?(?:log|sign)[ -]?in (?:to|or|with|page|required)\b|\b(?:log|sign)[ -]?in\s*(?:$|[|·•:»–—-])"
        + @"|\b(?:log|sign)[ -]?in\s*(?:[/,&]|and\b)\s*(?:sign[ -]?up|regist|create)"
        + "|" + TitleStart + @"(?:вход|войти)(?: в (?:свой |ваш )?(?:личн|кабинет|аккаунт|систем|профил|уч[её]тн)| на сайт\b"
        + @"|\s*(?:[/,&]|и\b|или\b)\s*(?:за)?регистр|" + TitleEnd + ")"
        + "|" + TitleStart + @"регистрация\s*(?:[/,&]|и\b|или\b)\s*вход" + TitleEnd
        + "|" + TitleStart + @"(?:(?:tizim|sayt|(?:shaxsiy )?kabinet|profil|akkaunt)ga )?kirish"
        + @"(?:\s*(?:[/,&]|va\b|yoki\b)\s*ro.?yxat|" + TitleEnd + ")",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SignInTitle();

    // An age question, or a consent demanded before going on, in English, Russian and Uzbek.
    [GeneratedRegex(
        @"\bare you (?:at least |over )?(?:18|21)\b|\bare you of (?:legal )?age\b|\bage verification\b"
        + @"|\b(?:confirm|verify) (?:your age\b|(?:that )?you(?: are|['’]re) (?:at least |over )?(?:18|21)\b)"
        + @"|\b(?:you (?:must|need to|have to)|please) (?:accept|agree)\b[^.!?<]{0,80}\bto (?:continue|enter|proceed)\b"
        + @"|\bto (?:continue|enter|proceed),? (?:you (?:must|need to|have to)|please) (?:accept|agree)\b"
        + @"|\bвам (?:уже )?(?:есть|исполнилось|больше) 18\b|\bвам уже 18\b|\bвы достигли (?:18|совершеннолетия)"
        + @"|\b(?:подтвердите|подтверждение|проверка) (?:(?:свой|ваш|своего|вашего) )?возраст"
        + @"|\b(?:чтобы|для того чтобы) (?:продолжить|войти),? (?:пожалуйста, )?"
        + @"(?:примите|согласитесь|необходимо|нужно)[^.!?<]{0,60}(?:услови|соглас|правил|соглашени|cookie)"
        + @"|\bдля продолжения (?:необходимо|нужно|требуется)[^.!?<]{0,40}соглас"
        + @"|\b18 yosh(?:ga|dan) (?:to.lgan|katta)mi|\byosh(?:ingiz)?ni tasdiql|\b18 ёш(?:га|дан) (?:тўлган|катта)ми"
        + @"|\bёш(?:ингиз)?ни тасдиқл|\bdavom etish uchun\b[^.!?<]{0,80}\b(?:rozilik|rozi bo|qabul qil)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GateQuestion();

    // A button, a link or a submit input whose label answers yes, enters or accepts.
    [GeneratedRegex(
        @"(?:<(?:button|a)\b[^>]*>(?:\s*<[^>]*>)*[^<]{0,60}?"
        + @"|<input\b(?=[^>]*\btype\s*=\s*[""']?(?:submit|button))[^>]*?\bvalue\s*=\s*[""'][^""'<>]{0,60}?)"
        + @"\b(?:yes|enter|agree|accept|confirm|continue|i am|i['’]m|да|мне есть|мне уже|войти|принять|принимаю|согласен|согласна"
        + @"|продолжить|подтвердить|подтверждаю|ha|kirish|roziman|tasdiqlayman|qabul qilaman|davom etish)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ConfirmControl();

    [GeneratedRegex(@"<article\b|application/ld\+json|\bitem(?:scope|type)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ArticleOrData();

    [GeneratedRegex(@"<li\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"<a\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    // What a reader never sees: scripts, styles, comments and the tags themselves.
    [GeneratedRegex(@"<(script|style|noscript|title|template)\b[^>]*>.*?</\1\s*>|<!--.*?-->|<[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Markup();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    [GeneratedRegex("<title[^>]*>[^<]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Title();

    [GeneratedRegex(@"<input[^>]*type\s*=\s*[""']?password", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PasswordField();

    internal static bool HasCloudflareChallenge(IEnumerable<KeyValuePair<string, string>> headers)
    {
        return headers.Any(header => header.Key.Equals("cf-mitigated", StringComparison.OrdinalIgnoreCase)
            && header.Value.Trim().Equals("challenge", StringComparison.OrdinalIgnoreCase));
    }

    internal static TimeSpan? ParseRetryAfter(IEnumerable<KeyValuePair<string, string>> headers, DateTimeOffset now)
    {
        string? value = headers.FirstOrDefault(header => header.Key.Equals("Retry-After", StringComparison.OrdinalIgnoreCase)).Value;

        if (value is null)
            return null;
        if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) && seconds >= 0)
            return TimeSpan.FromSeconds(Math.Min(seconds, 31536000));
        // A timestamp states a time; without this check "3.5" reads as 5 March.
        if (value.Contains(':') && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            return date > now ? date - now : TimeSpan.Zero;

        return null;
    }

    private ChallengeVerdict Verdict(
        FetchOutcomeType outcome,
        string evidence,
        ChallengeType? kind = null,
        TimeSpan? retryAfter = null)
    {
        return new()
        {
            OutcomeType = outcome,
            Type = kind,
            RetryAfter = retryAfter,
            DetectorKey = Key,
            Evidence = evidence
        };
    }

    private static bool Has(string text, params string[] markers)
    {
        return markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }
}
