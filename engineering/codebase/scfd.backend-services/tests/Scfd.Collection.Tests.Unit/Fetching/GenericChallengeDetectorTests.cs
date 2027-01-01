using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Fetching;

public sealed class GenericChallengeDetectorTests
{
    [Theory]
    [InlineData(403, "<html>Access denied</html>", FetchOutcomeType.Blocked, null)]
    [InlineData(200, "<html>Just a moment... /cdn-cgi/challenge-platform/</html>", FetchOutcomeType.Challenge, ChallengeType.JsInterstitial)]
    [InlineData(200, "<html>Verify you are human <div class='g-recaptcha'></div></html>", FetchOutcomeType.Challenge, ChallengeType.CaptchaRecaptcha)]
    [InlineData(200, "<html>You are now in line</html>", FetchOutcomeType.WaitingRoom, ChallengeType.WaitingRoom)]
    [InlineData(200, "<html>Sign in to continue</html>", FetchOutcomeType.LoginRequired, ChallengeType.LoginWall)]
    [InlineData(429, "<html>captcha</html>", FetchOutcomeType.RateLimited, null)]
    public void Detect_ShouldClassifyRefusals(
        int status,
        string body,
        FetchOutcomeType outcome,
        ChallengeType? kind)
    {
        var clock = new FetchTestHost.TestClock();
        var verdict = new GenericChallengeDetector(new UtcClock(clock)).Detect(Probe(status, body));
        verdict!.OutcomeType.Should().Be(outcome);
        verdict.Type.Should().Be(kind);
    }

    [Fact]
    public void Detect_ShouldLeaveAnEmbeddedContactFormReadable_WhenThePageHasAWidget()
    {
        new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(200,
            "<html><h1>Concert on Friday</h1><form><div class='g-recaptcha'></div></form></html>")).Should().BeNull();
    }

    [Theory]
    [InlineData("ru-fashion-listing.html", "Just a moment...")]
    [InlineData("ru-fashion-listing.html", "Checking your browser")]
    [InlineData("ru-fashion-listing.html", "login required")]
    [InlineData("wave1-structured.html", "Sign in to continue")]
    [InlineData("wave1-structured.html", "log in to continue")]
    public void Detect_ShouldReadAPageAsContent_WhenAWallPhraseOnlyStandsInItsText(string fixture, string phrase)
    {
        string page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Pages", fixture))
            .Replace("</body>", $"<p>{phrase}</p></body>", StringComparison.Ordinal);

        page.Should().Contain(phrase);
        new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(200, page)).Should().BeNull();
    }

    [Theory]
    [InlineData(200, "<title>Just a moment...</title><form id='challenge-form'></form>", FetchOutcomeType.Challenge)]
    [InlineData(200, "<form id='challenge-form'></form><p>Checking your browser</p>", FetchOutcomeType.Challenge)]
    [InlineData(200, "<title>Login required</title>", FetchOutcomeType.LoginRequired)]
    [InlineData(200, "<p>Log in to continue</p><form><input type=\"password\"></form>", FetchOutcomeType.LoginRequired)]
    [InlineData(200, "<script src='/cdn-cgi/challenge-platform/x.js'></script>", FetchOutcomeType.Challenge)]
    [InlineData(401, "<p>Login required</p>", FetchOutcomeType.LoginRequired)]
    [InlineData(403, "<p>Just a moment...</p>", FetchOutcomeType.Challenge)]
    [InlineData(503, "<p>Checking your browser</p>", FetchOutcomeType.Challenge)]
    public void Detect_ShouldNameTheWall_WhenALongPageShowsMoreThanAPhrase(
        int status,
        string wall,
        FetchOutcomeType outcome)
    {
        string page = $"<html>{wall}<body>{new string('a', 4000)}</body></html>";

        new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(status, page))!.OutcomeType.Should().Be(outcome);
    }

    /// <summary>The developer has not decided the source's posture yet, so the wait stays the answer.</summary>
    [Fact]
    public void Detect_ShouldReadCraftfairsWholePageAsAChallenge_WhenItCarriesCloudflaresPassiveScript()
    {
        string page = $"<html><title>Craft fair</title><body>{new string('a', 4000)}<script src='/cdn-cgi/challenge-platform/scripts/jsd/main.js'></script></body></html>";

        var verdict = new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(200, page));

        (verdict!.OutcomeType, verdict.Type).Should().Be((FetchOutcomeType.Challenge, ChallengeType.JsInterstitial));
    }

    [Theory]
    [InlineData(200, "<title>Not available in your country</title>", FetchOutcomeType.Blocked)]
    [InlineData(200, "<p>Not available in your country</p>", null)]
    [InlineData(404, "<p>Not available in your country</p>", null)]
    [InlineData(403, "<p>Not available in your country</p>", FetchOutcomeType.Blocked)]
    public void Detect_ShouldNameAGeoBlock_OnlyWhenALongPageIsARefusalOrSaysSoInItsTitle(
        int status,
        string sign,
        FetchOutcomeType? outcome)
    {
        var verdict = new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(status, $"<html>{sign}{new string('a', 4000)}</html>"));

        (verdict?.OutcomeType).Should().Be(outcome);
        (verdict?.Type).Should().Be(outcome is null ? null : ChallengeType.GeoBlock);
    }

    [Theory]
    [InlineData("/item/1", "/uz/Login.aspx", true)]
    [InlineData("/item/1", "/users/sign_in/", true)]
    [InlineData("/item/1", "/news/login-tips", false)]
    [InlineData("/login", "/login/form", false)]
    [InlineData("/login", "/login", false)]
    public void Detect_ShouldNameTheLoginWall_WhenAPageLandedOnTheSignInPage(
        string asked,
        string answered,
        bool isWall)
    {
        var probe = Probe(200, $"<html><h1>Welcome</h1>{new string('a', 4000)}</html>") with
        {
            RequestUri = new Uri("https://example.com" + asked), FinalUri = new Uri("https://example.com" + answered),
        };

        (new GenericChallengeDetector(SystemUtcClock.Instance).Detect(probe)?.Type).Should().Be(isWall ? ChallengeType.LoginWall : null);
        (new GenericChallengeDetector(SystemUtcClock.Instance).Detect(probe) is not null).Should().Be(isWall);
    }

    [Theory]
    [InlineData("Вход", true)]
    [InlineData("Вход в личный кабинет", true)]
    [InlineData("Ярмарка — Войти", true)]
    [InlineData("Customer Login | Fair", true)]
    [InlineData("Please log in to the fair", true)]
    [InlineData("Tizimga kirish", true)]
    [InlineData("Вход и регистрация | Ярмарка", true)]
    [InlineData("Вход / Регистрация", true)]
    [InlineData("Войти или зарегистрироваться", true)]
    [InlineData("Регистрация и вход", true)]
    [InlineData("Login / Register", true)]
    [InlineData("Sign in &amp; Sign up — Fair", true)]
    [InlineData("Kirish yoki ro'yxatdan o'tish", true)]
    [InlineData("Концерт — вход — бесплатно", false)]
    [InlineData("Bahor yarmarkasi | Kirish | 20 000 so'm", false)]
    [InlineData("Вход и выставка — свободно", false)]
    [InlineData("Вход | 24.example", true)]
    [InlineData("Kirish | 7x7 bozor", true)]
    [InlineData("Концерт | Вход | 18+", false)]
    [InlineData("Вход свободный: концерт в пятницу", false)]
    [InlineData("Выставка — вход 50 000 сум", false)]
    [InlineData("Сдаётся магазин, отдельный вход", false)]
    [InlineData("Kirish bepul: bahor yarmarkasi", false)]
    public void Detect_ShouldNameTheLoginWall_OnlyWhenARenamedPagesTitleAsksToSignIn(string title, bool isWall)
    {
        // Every page of the site carries its sign-in dialog, so the password field alone says nothing.
        var probe = Probe(200, $"<html><title>{title}</title><dialog><input type='password'></dialog>{new string('a', 4000)}</html>") with
        {
            RequestUri = new Uri("https://example.com/item/1"), FinalUri = new Uri("https://example.com/item/1-renamed"),
        };

        var verdict = new GenericChallengeDetector(SystemUtcClock.Instance).Detect(probe);

        (verdict?.OutcomeType).Should().Be(isWall ? FetchOutcomeType.LoginRequired : null);
    }

    [Theory]
    [InlineData("<title>Age verification</title>", "<button>Enter</button>")]
    [InlineData("<title>Welcome</title><p>Please confirm your age.</p>", "<a href='/in'>Yes, I am over 18</a>")]
    [InlineData("<p>Ёшингизни тасдиқланг</p>", "<input type='submit' value='Ha'>")]
    [InlineData("<p>Чтобы продолжить, примите условия сайта.</p>", "<button type='button'>Принимаю</button>")]
    public void Detect_ShouldNameTheGate_WhenTheWholePageIsItsQuestion(string question, string control)
    {
        var verdict = new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(200, $"<html>{question}{control}</html>"));

        (verdict!.OutcomeType, verdict.Type).Should().Be((FetchOutcomeType.UnexpectedContent, (ChallengeType?)null));
    }

    [Fact]
    public void Detect_ShouldNameTheGateByItsTitle_WhenItsStylesMakeThePageLong()
    {
        string page = $"<html><head><title>Age verification</title><style>{new string('a', 4000)}</style></head><button>Yes</button></html>";
        var detector = new GenericChallengeDetector(SystemUtcClock.Instance);

        detector.Detect(Probe(200, page))!.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        detector.Detect(Probe(200, page.Replace("</html>", "", StringComparison.Ordinal))).Should().BeNull("a probe cut short may miss the content");
    }

    [Theory]
    [InlineData(200, "<p>Are you 18 or older? Bring your passport.</p><button>Buy a ticket</button>")]
    [InlineData(200, "<p>Are you 18 or older?</p><p>No buttons here.</p>")]
    [InlineData(200, "<p>By continuing you agree to our use of cookies.</p><button>Accept</button>")]
    [InlineData(200, "<title>Night show 18+</title><p>Doors open at nine.</p><button>Enter</button>")]
    [InlineData(200, "<script>var ask = 'confirm your age';</script><p>Doors open at nine.</p><button>Yes</button>")]
    [InlineData(200, "<p>Confirm your age.</p><button>Yes</button><script type='application/ld+json'>{}</script>")]
    [InlineData(200, "<p>Confirm your age.</p><button>Yes</button><article><h1>A wine list</h1></article>")]
    [InlineData(200, "<p>Confirm your age.</p><button>Yes</button><ul><li>1</li><li>2</li><li>3</li><li>4</li><li>5</li></ul>")]
    [InlineData(404, "<p>Confirm your age.</p><button>Yes</button>")]
    public void Detect_ShouldKeepItAPage_WhenItIsNotSurelyAGate(int status, string page)
    {
        new GenericChallengeDetector(SystemUtcClock.Instance).Detect(Probe(status, $"<html>{page}</html>")).Should().BeNull();
    }

    [Fact]
    public void Detect_ShouldReadHttpDateRetryAfter_WhenUnavailable()
    {
        var clock = new FetchTestHost.TestClock();
        var verdict = new GenericChallengeDetector(new UtcClock(clock)).Detect(Probe(503, "busy") with
        {
            Headers = [new("Retry-After", clock.Now.AddMinutes(10).ToString("r"))]
        });
        verdict!.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        verdict.RetryAfter.Should().Be(TimeSpan.FromMinutes(10));
    }

    [Theory]
    [InlineData("3.5", null)]
    [InlineData("120", 120)]
    [InlineData("Tue, 27 Oct 2026 10:10:00 GMT", 600)]
    [InlineData("2026-10-27T10:10:00Z", 600)]
    public void ParseRetryAfter_ShouldReadSecondsOrATimestamp_AndNeverANumberAsADate(string value, int? seconds)
    {
        var clock = new FetchTestHost.TestClock();

        var wait = GenericChallengeDetector.ParseRetryAfter([new("Retry-After", value)], clock.Now);

        wait.Should().Be(seconds is { } stated ? TimeSpan.FromSeconds(stated) : null);
    }

    private static ChallengeProbe Probe(int status, string body)
    {
        return new()
        {
            RequestUri = new Uri("https://example.com/event"), FinalUri = new Uri("https://example.com/event"),
            StatusCode = status, ContentType = "text/html", Body = body
        };
    }
}
