using System.Globalization;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Recognizes generic refusals and interstitials without attempting to clear them.</summary>
public sealed partial class GenericChallengeDetector(IUtcClock clock) : IChallengeDetector
{
    private const int ShortPageLength = 2048;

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
            return Verdict(FetchOutcomeType.Challenge, "cloudflare_challenge", retryAfter: retryAfter);

        return probe.StatusCode is 401 or 403
            ? Verdict(FetchOutcomeType.Blocked, "http_refusal", retryAfter: retryAfter)
            : null;
    }

    // On an answered page a phrase alone is content: a wall also has it in the title, shows its form or says little else.
    private static bool IsWallPhrase(ChallengeProbe probe, bool hasForm, params string[] phrases) =>
        Has(probe.Body, phrases) && (probe.StatusCode is < 200 or >= 300 || hasForm || probe.Body.Length < ShortPageLength
            || Has(Title().Match(probe.Body).Value, phrases));

    [GeneratedRegex("<title[^>]*>[^<]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Title();

    [GeneratedRegex(@"<input[^>]*type\s*=\s*[""']?password", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PasswordField();

    internal static bool HasCloudflareChallenge(IEnumerable<KeyValuePair<string, string>> headers) =>
        headers.Any(header => header.Key.Equals("cf-mitigated", StringComparison.OrdinalIgnoreCase)
            && header.Value.Trim().Equals("challenge", StringComparison.OrdinalIgnoreCase));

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

    private ChallengeVerdict Verdict(FetchOutcomeType outcome, string evidence, ChallengeType? kind = null, TimeSpan? retryAfter = null) =>
        new() { OutcomeType = outcome, Type = kind, RetryAfter = retryAfter, DetectorKey = Key, Evidence = evidence };

    private static bool Has(string text, params string[] markers) =>
        markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
