using AwesomeAssertions;
using Scfd.Tests.Shared;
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
    public void Detect_ShouldClassifyRefusals(int status, string body, FetchOutcomeType outcome, ChallengeType? kind)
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

    private static ChallengeProbe Probe(int status, string body) => new()
    {
        RequestUri = new Uri("https://example.com/event"), FinalUri = new Uri("https://example.com/event"),
        StatusCode = status, ContentType = "text/html", Body = body
    };
}
