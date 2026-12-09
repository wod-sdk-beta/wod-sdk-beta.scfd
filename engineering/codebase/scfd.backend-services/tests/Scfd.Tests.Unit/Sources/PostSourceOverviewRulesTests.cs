using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The overview's pure rules: the state order, the 14-day series, a section's collecting switch, the host's
/// health and the limits an update merges.</summary>
public sealed class PostSourceOverviewRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 15, 30, 0, TimeSpan.Zero);

    private static readonly PostSourceHealthModel Calm = new() { HostKey = "www.afisha.uz", MinDelayMs = 5000, ConsecutiveFailures = 0 };

    [Fact]
    public void State_ShouldNeedAttention_WhenTheHostIsPausedEvenWithARunQueuedBehindThePause()
    {
        var state = PostSourceOverviewRules.State(true, Calm with { PausedUntil = Now.AddHours(1), ConsecutiveFailures = 9 },
            PostFollowUpCapture(RunStatus.Failed), [Section(collecting: true)], [Stage(RunStatus.Failed, overdue: true)]);

        state.Should().Be(PostSourceCollectionStatus.NeedsAttention);
    }

    [Theory]
    [InlineData(0, RunStatus.Completed)]
    [InlineData(9, RunStatus.Failed)]
    public void State_ShouldBeCollecting_WhenARunIsActiveAndTheHostIsNotPaused(int failures, RunStatus last)
    {
        var state = PostSourceOverviewRules.State(true, Calm with { ConsecutiveFailures = failures }, PostFollowUpCapture(last), [], [Stage(last, overdue: true)]);

        state.Should().Be(PostSourceCollectionStatus.Collecting);
    }

    [Theory]
    [InlineData(true, 0, RunStatus.Completed)]
    [InlineData(false, 3, RunStatus.Completed)]
    [InlineData(false, 0, RunStatus.Failed)]
    public void State_ShouldNeedAttention_WhenTheHostIsPausedFailingOrTheLastPostFollowUpCaptureFailed(bool paused, int failures, RunStatus last)
    {
        var health = Calm with { PausedUntil = paused ? Now.AddMinutes(5) : null, ConsecutiveFailures = failures };

        PostSourceOverviewRules.State(false, health, PostFollowUpCapture(last), [Section(collecting: true)], []).Should().Be(PostSourceCollectionStatus.NeedsAttention);
    }

    [Fact]
    public void State_ShouldBeHealthyOrIdle_ByWhetherASectionCollects()
    {
        var partial = PostFollowUpCapture(RunStatus.Partial);

        PostSourceOverviewRules.State(false, Calm with { ConsecutiveFailures = 2 }, partial, [Section(false), Section(true)], [])
            .Should().Be(PostSourceCollectionStatus.Healthy);
        PostSourceOverviewRules.State(false, Calm, partial, [Section(false)], []).Should().Be(PostSourceCollectionStatus.Idle);
        PostSourceOverviewRules.State(false, Calm, null, [], []).Should().Be(PostSourceCollectionStatus.Idle);
    }

    [Fact]
    public void State_ShouldNeedAttention_WhenAStageFailed_ButNotWhenItWasCancelledInterruptedOrIsOverdue()
    {
        var partial = PostFollowUpCapture(RunStatus.Partial);

        PostSourceOverviewRules.State(false, Calm, partial, [Section(true)], [Stage(RunStatus.Completed), Stage(RunStatus.Failed)])
            .Should().Be(PostSourceCollectionStatus.NeedsAttention);
        PostSourceOverviewRules.State(false, Calm, partial, [Section(true)], [Stage(null, overdue: true)])
            .Should().Be(PostSourceCollectionStatus.Healthy);
        PostSourceOverviewRules.State(false, Calm, partial, [Section(true)], [Stage(RunStatus.Cancelled), Stage(RunStatus.Interrupted), Stage(null)])
            .Should().Be(PostSourceCollectionStatus.Healthy);
    }

    [Fact]
    public void DailySeries_ShouldPlaceFourteenUtcDaysOldestFirst_WithTodayLast()
    {
        var today = DateOnly.FromDateTime(Now.UtcDateTime);
        var counts = new Dictionary<DateOnly, int>
        {
            [today] = 4, [today.AddDays(-1)] = 2, [today.AddDays(-13)] = 1, [today.AddDays(-14)] = 99, [today.AddDays(1)] = 99,
        };

        var series = PostSourceOverviewRules.DailySeries(counts, Now);

        series.Should().Equal(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 4);
    }

    [Fact]
    public void SeriesStart_ShouldBeMidnightUtcThirteenDaysBeforeToday()
    {
        PostSourceOverviewRules.SeriesStart(Now).Should().Be(new DateTimeOffset(2026, 10, 28, 0, 0, 0, TimeSpan.Zero));
        PostSourceOverviewRules.SeriesStart(new DateTimeOffset(2026, 11, 11, 1, 0, 0, TimeSpan.FromHours(5)))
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

        PostSourceOverviewRules.IsCollecting(pipeline).Should().BeTrue();
        PostSourceOverviewRules.IsCollecting(pipeline with { Status = PipelineStatus.Paused }).Should().BeFalse();
        PostSourceOverviewRules.IsCollecting(pipeline with { Status = PipelineStatus.PendingApproval }).Should().BeFalse();
        PostSourceOverviewRules.IsCollecting(pipeline with { Schedules = [pipeline.Schedules[0] with { IsEnabled = false }] }).Should().BeFalse();
        PostSourceOverviewRules.IsCollecting(pipeline with { Schedules = [pipeline.Schedules[0] with { Type = WorkType.Check }] }).Should().BeFalse();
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

        PostSourceOverviewRules.IsCollecting(pipeline).Should().BeTrue();
        PostSourceCollectionSelection.ManualKind(pipeline).Should().Be(kind);
        var manual = pipeline with { Schedules = [schedule with { ModeType = ScheduleModeType.Manual, IsEnabled = false }] };
        PostSourceOverviewRules.IsCollecting(manual).Should().BeFalse();
        PostSourceCollectionSelection.ManualKind(manual).Should().Be(kind);
        var disabled = pipeline with { Schedules = [schedule with { Stage = new() { IsDisabled = true } }] };
        PostSourceOverviewRules.IsCollecting(disabled).Should().BeFalse();
        PostSourceCollectionSelection.ManualKind(disabled).Should().BeNull();
        PostSourceCollectionSelection.ManualKind(pipeline with { Status = PipelineStatus.Paused }).Should().BeNull();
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
        PostSourceCollectionSelection.ManualKind(staged).Should().Be(WorkType.PostFollowUpCapture);
        PostSourceCollectionSelection.ManualKind(staged with { Schedules = [schedule with { Type = WorkType.Capture }, schedule with { Type = WorkType.PostContentProcessing }] })
            .Should().Be(WorkType.Capture);
    }

    [Fact]
    public void Health_ShouldReportTheLaterCurrentPause_AndTheWorstFailures()
    {
        var host = new PostSourceOverviewRules.HostState(5000, Now.AddMinutes(5), "Challenge", 1, Now.AddMinutes(30), "CaptchaRecaptcha", 4);

        var health = PostSourceOverviewRules.Health("www.afisha.uz", host, null, Now);

        health.Should().Match<PostSourceHealthModel>(value => value.HostKey == "www.afisha.uz" && value.MinDelayMs == 5000
            && value.PausedUntil == Now.AddMinutes(30) && value.PauseReasonType == FetchOutcomeType.Challenge && value.ConsecutiveFailures == 4);
    }

    [Theory]
    [InlineData("rate_limited")]
    [InlineData("RateLimited")]
    public void Health_ShouldReadTheHostsPauseOutcome_InTheStoredOrTheOlderForm(string stored)
    {
        var host = new PostSourceOverviewRules.HostState(5000, Now.AddMinutes(5), stored, 1, null, null, 0);

        PostSourceOverviewRules.Health("www.afisha.uz", host, null, Now).PauseReasonType.Should().Be(FetchOutcomeType.RateLimited);
    }

    [Fact]
    public void Health_ShouldOmitAnEndedPause_AndDefaultThePaceOfAnUnknownHost()
    {
        var ended = new PostSourceOverviewRules.HostState(3000, Now.AddMinutes(-1), "RateLimited", 0, null, null, 0);
        var refusal = new PostSourceRefusalModel { At = Now.AddHours(-2), OutcomeType = FetchOutcomeType.RateLimited, Message = "429" };

        var health = PostSourceOverviewRules.Health("x.example", ended, refusal, Now);
        var unknown = PostSourceOverviewRules.Health("y.example", null, null, Now);

        health.PausedUntil.Should().BeNull();
        health.PauseReasonType.Should().BeNull();
        health.LastRefusal.Should().Be(refusal);
        unknown.MinDelayMs.Should().Be(PostSourceConstants.DefaultReadingDelayMs);
        unknown.ConsecutiveFailures.Should().Be(0);
    }

    [Fact]
    public void MergeLimits_ShouldReplaceOnlyStatedValues_AndBoundMaxPages()
    {
        var stored = new PipelineLimits { MaxPages = 3, MaxItems = 100 };

        RegistrationRules.MergeLimits(stored, null).Limits.Should().Be(stored);
        RegistrationRules.MergeLimits(stored, new PipelineLimits { MaxPages = 50 }).Limits.Should().Be(stored with { MaxPages = 50 });
        RegistrationRules.MergeLimits(stored, new PipelineLimits { MaxPages = 51 }).Error.Should().NotBeNull();
        RegistrationRules.MergeLimits(stored, new PipelineLimits { MaxPages = 0 }).Error.Should().NotBeNull();
        RegistrationRules.MergeLimits(stored, new PipelineLimits { MaxItems = 0 }).Error.Should().NotBeNull();
    }

    private static PostSourcePostFollowUpCaptureModel PostFollowUpCapture(RunStatus status) => new()
    {
        RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), At = Now, Status = status, NewPosts = 4, Found = 23,
    };

    private static PostSourceStageSummaryModel Stage(RunStatus? last, bool overdue = false) => new()
    {
        Type = WorkType.PostFollowUpCapture, ModeType = PostSourceStageModeType.Scheduled, Every = TimeSpan.FromHours(1), NextDueAt = Now.AddHours(overdue ? -2 : 1),
        LastRun = last is { } status ? PostFollowUpCapture(status) : null, IsOverdue = overdue,
    };

    private static PostSourceSectionModel Section(bool collecting) => new()
    {
        PipelineId = Guid.NewGuid(), IsCollecting = collecting, IsPaused = !collecting, Posts = 0, Subscribers = 0,
    };

    private static PipelineModel Pipeline(PipelineStatus state, params ScheduleModel[] schedules) => new()
    {
        Id = Guid.NewGuid(), PostSourceId = Guid.NewGuid(), ScopeKey = PipelineConstants.WholeScopeKey,
        Scope = new PipelineScope(), Status = state, IsPinned = false, AiModeType = AiModeType.Off, Limits = new PipelineLimits(),
        Steps = new Dictionary<string, StepOverride>(), Schedules = schedules, CreatedAtUtc = Now,
    };
}
