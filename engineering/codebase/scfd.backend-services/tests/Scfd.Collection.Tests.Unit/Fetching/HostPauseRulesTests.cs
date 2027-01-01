using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Pins what pauses a host and for how long, which the fetch and SCFD's engine both ask.</summary>
public sealed class HostPauseRulesTests
{
    [Theory]
    [InlineData(FetchOutcomeType.Challenge, 403, null, true)]
    [InlineData(FetchOutcomeType.LoginRequired, 200, null, true)]
    [InlineData(FetchOutcomeType.Restricted, 451, null, true)]
    [InlineData(FetchOutcomeType.NetworkError, null, null, true)]
    [InlineData(FetchOutcomeType.HttpError, null, null, true)]
    [InlineData(FetchOutcomeType.HttpError, 400, null, true)]
    [InlineData(FetchOutcomeType.HttpError, 500, null, true)]
    [InlineData(FetchOutcomeType.HttpError, 405, null, false)]
    [InlineData(FetchOutcomeType.HttpError, 431, 600, false)]
    [InlineData(FetchOutcomeType.RobotsDisallowed, 403, null, false)]
    [InlineData(FetchOutcomeType.RobotsDisallowed, 403, 300, true)]
    [InlineData(FetchOutcomeType.FetchTimeout, null, null, false)]
    [InlineData(FetchOutcomeType.FetchTimeout, 408, 300, true)]
    [InlineData(FetchOutcomeType.CapabilityUnavailable, 503, null, false)]
    [InlineData(FetchOutcomeType.InvalidRedirect, 502, null, false)]
    [InlineData(FetchOutcomeType.UnexpectedContent, 200, null, false)]
    [InlineData(FetchOutcomeType.Gone, 404, null, false)]
    [InlineData(FetchOutcomeType.Ok, 200, null, false)]
    public void ShouldPauseHost_ShouldTellTheHostsAnswersFromOnePages(
        FetchOutcomeType outcome,
        int? status,
        int? wait,
        bool expected)
    {
        HostPauseRules.ShouldPauseHost(outcome, status, wait is { } seconds ? TimeSpan.FromSeconds(seconds) : null).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, null, 5)]
    [InlineData(1, null, 10)]
    [InlineData(3, null, 40)]
    [InlineData(4, null, 60)]
    [InlineData(1000, null, 60)]
    [InlineData(0, 3, 5)]
    [InlineData(4, 90, 90)]
    public void PauseFor_ShouldDoubleUpToItsMaximum_AndNeverEndBeforeTheWaitTheAnswerNames(
        int failures,
        int? asked,
        int minutes)
    {
        HostPauseRules.PauseFor(failures, TimeSpan.FromMinutes(5), HostPauseRules.MaximumPause, asked is { } wait ? TimeSpan.FromMinutes(wait) : null)
            .Should().Be(TimeSpan.FromMinutes(minutes));
    }
}
