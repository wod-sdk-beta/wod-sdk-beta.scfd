using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Sources;

/// <summary>Summary stage and backlog rules: queued and failed details stay apart, the warning counts both.</summary>
public sealed class ContentSourceSummaryRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static readonly ContentSourceHealthModel Calm = new() { HostKey = "www.afisha.uz", MinDelayMs = 5000, ConsecutiveFailures = 0 };

    [Fact]
    public void Stage_ShouldKeepTheQueuedAndFailedDetailsApart_OnThePostFollowUpCaptureStageOnly()
    {
        var pipeline = Pipeline();

        ContentSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, 3, 2, Now)
            .Should().Match<ContentSourceStageSummaryModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        ContentSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, null, null, Now)
            .Should().Match<ContentSourceStageSummaryModel>(stage => stage.Pending == 0 && stage.Failed == 0);
        ContentSourceSummaryRules.Stage(pipeline, WorkType.PostPreviewCapture, null, null, 3, 2, Now)
            .Should().Match<ContentSourceStageSummaryModel>(stage => stage.Pending == null && stage.Failed == null);
    }

    [Theory]
    [InlineData(3, 2, 5)]
    [InlineData(0, 2, 2)]
    [InlineData(3, 0, 3)]
    public void Attention_ShouldWarnOfTheBacklog_ByItsQueuedAndFailedTotal(
        long pending,
        long failed,
        int count)
    {
        var pipeline = Pipeline();
        var stage = ContentSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, pending, failed, Now);

        ContentSourceSummaryRules.Backlog(stage).Should().Be(count);
        ContentSourceSummaryRules.Attention([Section(pipeline, stage)], Calm, null, 0, null, Now).Should().ContainSingle().Which.Should()
            .Match<ContentSourceAttentionModel>(item => item.Type == ContentSourceAttentionType.Backlog && item.SeverityLevel == ContentSourceAttentionSeverityLevel.Warning
                && item.PipelineId == pipeline.Id && item.StageType == WorkType.PostFollowUpCapture && item.Count == count);
    }

    [Fact]
    public void Attention_ShouldRaiseNoBacklog_WhenNothingWaitsOrTheLastRunCompleted()
    {
        var pipeline = Pipeline();
        var empty = ContentSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, 0, 0, Now);
        var completed = ContentSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, Run(RunStatus.Completed), null, 3, 2, Now);

        ContentSourceSummaryRules.Attention([Section(pipeline, empty)], Calm, null, 0, null, Now).Should().BeEmpty();
        ContentSourceSummaryRules.Attention([Section(pipeline, completed)], Calm, null, 0, null, Now).Should().BeEmpty();
    }

    private static ContentSourcePostFollowUpCaptureModel Run(RunStatus status)
    {
        return new()
        {
            RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), At = Now.AddHours(-1), Status = status, NewPosts = 0, Found = 0,
        };
    }

    private static ContentSourceSummarySectionModel Section(PipelineModel pipeline, ContentSourceStageSummaryModel stage)
    {
        return new()
        {
            PipelineId = pipeline.Id, Name = "Whole site", Subscribers = 0, Stages = [stage],
        };
    }

    private static PipelineModel Pipeline()
    {
        return new()
        {
            Id = Guid.NewGuid(), ContentSourceId = Guid.NewGuid(), ScopeKey = PipelineConstants.WholeScopeKey,
            Scope = new PipelineScope(), Status = PipelineStatus.Active, IsPinned = false,
            Limits = new PipelineLimits(),
            Steps = new Dictionary<string, StepOverride>(), Schedules = [], CreatedAtUtc = Now,
        };
    }
}
