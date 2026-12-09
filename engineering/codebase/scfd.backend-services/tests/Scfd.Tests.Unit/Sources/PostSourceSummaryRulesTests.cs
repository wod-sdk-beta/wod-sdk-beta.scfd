using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The summary's stage and backlog rules: the Post FollowUp Capture stage keeps its queued and failed details
/// apart, and the backlog warning counts both.</summary>
public sealed class PostSourceSummaryRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static readonly PostSourceHealthModel Calm = new() { HostKey = "www.afisha.uz", MinDelayMs = 5000, ConsecutiveFailures = 0 };

    [Fact]
    public void Stage_ShouldKeepTheQueuedAndFailedDetailsApart_OnThePostFollowUpCaptureStageOnly()
    {
        var pipeline = Pipeline();

        PostSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, 3, 2, Now)
            .Should().Match<PostSourceStageSummaryModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        PostSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, null, null, Now)
            .Should().Match<PostSourceStageSummaryModel>(stage => stage.Pending == 0 && stage.Failed == 0);
        PostSourceSummaryRules.Stage(pipeline, WorkType.PostPreviewCapture, null, null, 3, 2, Now)
            .Should().Match<PostSourceStageSummaryModel>(stage => stage.Pending == null && stage.Failed == null);
    }

    [Theory]
    [InlineData(3, 2, 5)]
    [InlineData(0, 2, 2)]
    [InlineData(3, 0, 3)]
    public void Attention_ShouldWarnOfTheBacklog_ByItsQueuedAndFailedTotal(long pending, long failed, int count)
    {
        var pipeline = Pipeline();
        var stage = PostSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, pending, failed, Now);

        PostSourceSummaryRules.Backlog(stage).Should().Be(count);
        PostSourceSummaryRules.Attention([Section(pipeline, stage)], Calm, null, 0, null, Now).Should().ContainSingle().Which.Should()
            .Match<PostSourceAttentionModel>(item => item.Type == PostSourceAttentionType.Backlog && item.SeverityLevel == PostSourceAttentionSeverityLevel.Warning
                && item.PipelineId == pipeline.Id && item.StageType == WorkType.PostFollowUpCapture && item.Count == count);
    }

    [Fact]
    public void Attention_ShouldRaiseNoBacklog_WhenNothingWaitsOrTheLastRunCompleted()
    {
        var pipeline = Pipeline();
        var empty = PostSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, null, null, 0, 0, Now);
        var completed = PostSourceSummaryRules.Stage(pipeline, WorkType.PostFollowUpCapture, Run(RunStatus.Completed), null, 3, 2, Now);

        PostSourceSummaryRules.Attention([Section(pipeline, empty)], Calm, null, 0, null, Now).Should().BeEmpty();
        PostSourceSummaryRules.Attention([Section(pipeline, completed)], Calm, null, 0, null, Now).Should().BeEmpty();
    }

    private static PostSourcePostFollowUpCaptureModel Run(RunStatus status) => new()
    {
        RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), At = Now.AddHours(-1), Status = status, NewPosts = 0, Found = 0,
    };

    private static PostSourceSummarySectionModel Section(PipelineModel pipeline, PostSourceStageSummaryModel stage) => new()
    {
        PipelineId = pipeline.Id, Name = "Whole site", Subscribers = 0, Stages = [stage],
    };

    private static PipelineModel Pipeline() => new()
    {
        Id = Guid.NewGuid(), PostSourceId = Guid.NewGuid(), ScopeKey = PipelineConstants.WholeScopeKey,
        Scope = new PipelineScope(), Status = PipelineStatus.Active, IsPinned = false, AiModeType = AiModeType.Off, Limits = new PipelineLimits(),
        Steps = new Dictionary<string, StepOverride>(), Schedules = [], CreatedAtUtc = Now,
    };
}
