using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The overview's pure rules: state order, 14-day series, collecting switch, host health, limits.</summary>
public sealed class ContentSourceOverviewRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 15, 30, 0, TimeSpan.Zero);

    private static readonly ContentSourceHealthModel Calm = new() { HostKey = "www.afisha.uz", MinDelayMs = 5000, ConsecutiveFailures = 0 };

    [Fact]
    public void State_ShouldNeedAttention_WhenTheHostIsPausedEvenWithARunQueuedBehindThePause()
    {
        var state = ContentSourceOverviewRules.State(true, Calm with { PausedUntil = Now.AddHours(1), ConsecutiveFailures = 9 },
            PostFollowUpCapture(RunStatus.Failed), [Section(collecting: true)], [Stage(RunStatus.Failed, overdue: true)]);

        state.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
    }

    [Theory]
    [InlineData(0, RunStatus.Completed)]
    [InlineData(9, RunStatus.Failed)]
    public void State_ShouldBeCollecting_WhenARunIsActiveAndTheHostIsNotPaused(int failures, RunStatus last)
    {
        var state = ContentSourceOverviewRules.State(true, Calm with { ConsecutiveFailures = failures }, PostFollowUpCapture(last), [], [Stage(last, overdue: true)]);

        state.Should().Be(ContentSourceCollectionStatus.Collecting);
    }

    [Theory]
    [InlineData(true, 0, RunStatus.Completed)]
    [InlineData(false, 3, RunStatus.Completed)]
    [InlineData(false, 0, RunStatus.Failed)]
    public void State_ShouldNeedAttention_WhenTheHostIsPausedFailingOrTheLastPostFollowUpCaptureFailed(
        bool paused,
        int failures,
        RunStatus last)
    {
        var health = Calm with { PausedUntil = paused ? Now.AddMinutes(5) : null, ConsecutiveFailures = failures };

        ContentSourceOverviewRules.State(false, health, PostFollowUpCapture(last), [Section(collecting: true)], []).Should().Be(ContentSourceCollectionStatus.NeedsAttention);
    }

    [Fact]
    public void State_ShouldBeHealthyOrIdle_ByWhetherASectionCollects()
    {
        var partial = PostFollowUpCapture(RunStatus.Partial);

        ContentSourceOverviewRules.State(false, Calm with { ConsecutiveFailures = 2 }, partial, [Section(false), Section(true)], [])
            .Should().Be(ContentSourceCollectionStatus.Healthy);
        ContentSourceOverviewRules.State(false, Calm, partial, [Section(false)], []).Should().Be(ContentSourceCollectionStatus.Idle);
        ContentSourceOverviewRules.State(false, Calm, null, [], []).Should().Be(ContentSourceCollectionStatus.Idle);
    }

    [Fact]
    public void State_ShouldNeedAttention_WhenAStageFailed_ButNotWhenItWasCancelledInterruptedOrIsOverdue()
    {
        var partial = PostFollowUpCapture(RunStatus.Partial);

        ContentSourceOverviewRules.State(false, Calm, partial, [Section(true)], [Stage(RunStatus.Completed), Stage(RunStatus.Failed)])
            .Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        ContentSourceOverviewRules.State(false, Calm, partial, [Section(true)], [Stage(null, overdue: true)])
            .Should().Be(ContentSourceCollectionStatus.Healthy);
        ContentSourceOverviewRules.State(false, Calm, partial, [Section(true)], [Stage(RunStatus.Cancelled), Stage(RunStatus.Interrupted), Stage(null)])
            .Should().Be(ContentSourceCollectionStatus.Healthy);
    }

    [Fact]
    public void DailySeries_ShouldPlaceFourteenUtcDaysOldestFirst_WithTodayLast()
    {
        var today = DateOnly.FromDateTime(Now.UtcDateTime);
        var counts = new Dictionary<DateOnly, int>
        {
            [today] = 4, [today.AddDays(-1)] = 2, [today.AddDays(-13)] = 1, [today.AddDays(-14)] = 99, [today.AddDays(1)] = 99,
        };

        var series = ContentSourceOverviewRules.DailySeries(counts, Now);

        series.Should().Equal(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 4);
    }

    [Fact]
    public void SeriesStart_ShouldBeMidnightUtcThirteenDaysBeforeToday()
    {
        ContentSourceOverviewRules.SeriesStart(Now).Should().Be(new DateTimeOffset(2026, 10, 28, 0, 0, 0, TimeSpan.Zero));
        ContentSourceOverviewRules.SeriesStart(new DateTimeOffset(2026, 11, 11, 1, 0, 0, TimeSpan.FromHours(5)))
            .Should().Be(new DateTimeOffset(2026, 10, 28, 0, 0, 0, TimeSpan.Zero), "the day is the UTC day, 2026-11-10 20:00Z");
    }

    [Fact]
    public void IsCollecting_ShouldRequireAnActivePipelineWithAnEnabledCaptureSchedule()
    {
        var pipeline = Pipeline(PipelineStatus.Active, new ScheduleModel
        {
            Id = Guid.NewGuid(), Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6),
            TimeZone = PipelineConstants.DefaultTimeZone, IsEnabled = true,
        });

        ContentSourceOverviewRules.IsCollecting(pipeline).Should().BeTrue();
        ContentSourceOverviewRules.IsCollecting(pipeline with { Status = PipelineStatus.Paused }).Should().BeFalse();
        ContentSourceOverviewRules.IsCollecting(pipeline with { Status = PipelineStatus.Proposed }).Should().BeFalse();
        ContentSourceOverviewRules.IsCollecting(pipeline with { Schedules = [pipeline.Schedules[0] with { IsEnabled = false }] }).Should().BeFalse();
        ContentSourceOverviewRules.IsCollecting(pipeline with { Schedules = [pipeline.Schedules[0] with { Type = WorkType.Check }] }).Should().BeFalse();
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture)]
    [InlineData(WorkType.PostFollowUpCapture)]
    [InlineData(WorkType.PostContentProcessing)]
    public void StageSelection_ShouldDistinguishAutomationFromManualAvailability(WorkType kind)
    {
        var schedule = new ScheduleModel
        {
            Id = Guid.NewGuid(), Type = kind, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
            TimeZone = PipelineConstants.DefaultTimeZone, IsEnabled = true, Stage = new(),
        };
        var pipeline = Pipeline(PipelineStatus.Active, schedule);

        ContentSourceOverviewRules.IsCollecting(pipeline).Should().BeTrue();
        ContentSourceCollectionSelection.ManualKind(pipeline).Should().Be(kind);
        var manual = pipeline with { Schedules = [schedule with { ModeType = ScheduleModeType.Manual, IsEnabled = false }] };
        ContentSourceOverviewRules.IsCollecting(manual).Should().BeFalse();
        ContentSourceCollectionSelection.ManualKind(manual).Should().Be(kind);
        var disabled = pipeline with { Schedules = [schedule with { Stage = new() { IsDisabled = true } }] };
        ContentSourceOverviewRules.IsCollecting(disabled).Should().BeFalse();
        ContentSourceCollectionSelection.ManualKind(disabled).Should().BeNull();
        ContentSourceCollectionSelection.ManualKind(pipeline with { Status = PipelineStatus.Paused }).Should().BeNull();
    }

    [Fact]
    public void ManualSelection_ShouldUseTheSavedCapturePathBeforeIndependentProcessing()
    {
        var schedule = new ScheduleModel
        {
            Id = Guid.NewGuid(), Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
            TimeZone = PipelineConstants.DefaultTimeZone, IsEnabled = true, Stage = new(),
        };
        var staged = Pipeline(PipelineStatus.Active, schedule with { Type = WorkType.PostPreviewCapture }, schedule,
            schedule with { Type = WorkType.PostContentProcessing });
        ContentSourceCollectionSelection.ManualKind(staged).Should().Be(WorkType.PostFollowUpCapture);
        ContentSourceCollectionSelection.ManualKind(staged with { Schedules = [schedule with { Type = WorkType.Capture }, schedule with { Type = WorkType.PostContentProcessing }] })
            .Should().Be(WorkType.Capture);
    }

    [Fact]
    public void Health_ShouldReportTheLaterCurrentPause_AndTheWorstFailures()
    {
        var host = new ContentSourceOverviewRules.HostState(5000, Now.AddMinutes(5), "Challenge", 1, Now.AddMinutes(30), "CaptchaRecaptcha", 4);

        var health = ContentSourceOverviewRules.Health("www.afisha.uz", host, null, Now);

        health.Should().Match<ContentSourceHealthModel>(value => value.HostKey == "www.afisha.uz" && value.MinDelayMs == 5000
            && value.PausedUntil == Now.AddMinutes(30) && value.PauseReasonType == FetchOutcomeType.Challenge && value.ConsecutiveFailures == 4);
    }

    [Theory]
    [InlineData("CaptchaTurnstile", FetchOutcomeType.Challenge)]
    [InlineData("JsInterstitial", FetchOutcomeType.Challenge)]
    [InlineData("WaitingRoom", FetchOutcomeType.WaitingRoom)]
    [InlineData("LoginWall", FetchOutcomeType.LoginRequired)]
    [InlineData("GeoBlock", FetchOutcomeType.Blocked)]
    [InlineData("LegalRestriction", FetchOutcomeType.Restricted)]
    public void Health_ShouldNameTheOutcomeOfTheLanesKind_WhenTheLanePauseLastsLongest(string kind, FetchOutcomeType outcome)
    {
        var host = new ContentSourceOverviewRules.HostState(5000, Now.AddMinutes(5), "RateLimited", 1, Now.AddMinutes(30), kind, 1);

        ContentSourceOverviewRules.Health("www.afisha.uz", host, null, Now).PauseReasonType.Should().Be(outcome);
    }

    [Theory]
    [InlineData("rate_limited")]
    [InlineData("RateLimited")]
    public void Health_ShouldReadTheHostsPauseOutcome_InTheStoredOrTheOlderForm(string stored)
    {
        var host = new ContentSourceOverviewRules.HostState(5000, Now.AddMinutes(5), stored, 1, null, null, 0);

        ContentSourceOverviewRules.Health("www.afisha.uz", host, null, Now).PauseReasonType.Should().Be(FetchOutcomeType.RateLimited);
    }

    [Fact]
    public void Health_ShouldOmitAnEndedPause_AndDefaultThePaceOfAnUnknownHost()
    {
        var ended = new ContentSourceOverviewRules.HostState(3000, Now.AddMinutes(-1), "RateLimited", 0, null, null, 0);
        var refusal = new ContentSourceRefusalModel { At = Now.AddHours(-2), OutcomeType = FetchOutcomeType.RateLimited, Message = "429" };

        var health = ContentSourceOverviewRules.Health("x.example", ended, refusal, Now);
        var unknown = ContentSourceOverviewRules.Health("y.example", null, null, Now);

        health.PausedUntil.Should().BeNull();
        health.PauseReasonType.Should().BeNull();
        health.LastRefusal.Should().Be(refusal);
        unknown.MinDelayMs.Should().Be(ReadingPaceConstants.DefaultDelayMs);
        unknown.ConsecutiveFailures.Should().Be(0);
    }

    [Fact]
    public void MergeLimits_ShouldReplaceOnlyStatedValues_AndBoundMaxPages()
    {
        var stored = new PipelineLimits { MaxPages = 3, MaxItems = 100 };

        RegistrationRules.MergeLimits(stored, null).Should().Be(stored);
        RegistrationRules.MergeLimits(stored, new PipelineLimits { MaxPages = 50 }).Should().Be(stored with { MaxPages = 50 });
        foreach (var refused in new PipelineLimits[] { new() { MaxPages = PipelineConstants.MaxPagesCap + 1 }, new() { MaxPages = 0 }, new() { MaxItems = 0 } })
            RegistrationRules.ValidateLimits(refused).Should().NotBeNull();
    }

    private static ContentSourcePostFollowUpCaptureModel PostFollowUpCapture(RunStatus status)
    {
        return new()
        {
            RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), At = Now, Status = status, NewPosts = 4, Found = 23,
        };
    }

    private static ContentSourceStageSummaryModel Stage(RunStatus? last, bool overdue = false)
    {
        return new()
        {
            Type = WorkType.PostFollowUpCapture, ModeType = ContentSourceStageModeType.Scheduled, Every = TimeSpan.FromHours(1), NextDueAt = Now.AddHours(overdue ? -2 : 1),
            LastRun = last is { } status ? PostFollowUpCapture(status) : null, IsOverdue = overdue,
        };
    }

    private static ContentSourceSectionModel Section(bool collecting)
    {
        return new()
        {
            PipelineId = Guid.NewGuid(), IsCollecting = collecting, IsPaused = !collecting, Posts = 0, Subscribers = 0,
        };
    }

    private static PipelineModel Pipeline(PipelineStatus state, params ScheduleModel[] schedules)
    {
        return new()
        {
            Id = Guid.NewGuid(), ContentSourceId = Guid.NewGuid(), ScopeKey = PipelineConstants.WholeScopeKey,
            Scope = new PipelineScope(), Status = state, IsPinned = false, Limits = new PipelineLimits(),
            Steps = new Dictionary<string, StepOverride>(), Schedules = schedules, CreatedAtUtc = Now,
        };
    }
}
