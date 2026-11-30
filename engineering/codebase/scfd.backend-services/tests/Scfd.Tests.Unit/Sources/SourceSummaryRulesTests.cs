using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The summary's stage and backlog rules: the Post FollowUp Capture stage keeps its queued and failed details
/// apart, and the backlog warning counts both.</summary>
public sealed class SourceSummaryRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static readonly SourceHealthModel Calm = new() { HostKey = "www.afisha.uz", MinDelayMs = 5000, ConsecutiveFailures = 0 };

    [Fact]
    public void Stage_ShouldKeepTheQueuedAndFailedDetailsApart_OnThePostFollowUpCaptureStageOnly()
    {
        var pipeline = Pipeline();

        SourceSummaryRules.Stage(pipeline, WorkKind.PostFollowUpCapture, null, null, 3, 2, Now)
            .Should().Match<SourceStageSummaryModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        SourceSummaryRules.Stage(pipeline, WorkKind.PostFollowUpCapture, null, null, null, null, Now)
            .Should().Match<SourceStageSummaryModel>(stage => stage.Pending == 0 && stage.Failed == 0);
        SourceSummaryRules.Stage(pipeline, WorkKind.PostPreviewCapture, null, null, 3, 2, Now)
            .Should().Match<SourceStageSummaryModel>(stage => stage.Pending == null && stage.Failed == null);
    }

    [Theory]
    [InlineData(3, 2, 5)]
    [InlineData(0, 2, 2)]
    [InlineData(3, 0, 3)]
    public void Attention_ShouldWarnOfTheBacklog_ByItsQueuedAndFailedTotal(long pending, long failed, int count)
    {
        var pipeline = Pipeline();
        var stage = SourceSummaryRules.Stage(pipeline, WorkKind.PostFollowUpCapture, null, null, pending, failed, Now);

        SourceSummaryRules.Backlog(stage).Should().Be(count);
        SourceSummaryRules.Attention([Section(pipeline, stage)], Calm, null, 0, null, Now).Should().ContainSingle().Which.Should()
            .Match<SourceAttentionModel>(item => item.Kind == SourceAttentionKind.Backlog && item.Severity == SourceAttentionSeverity.Warning
                && item.PipelineId == pipeline.Id && item.StageKind == WorkKind.PostFollowUpCapture && item.Count == count);
    }

    [Fact]
    public void Attention_ShouldRaiseNoBacklog_WhenNothingWaitsOrTheLastRunCompleted()
    {
        var pipeline = Pipeline();
        var empty = SourceSummaryRules.Stage(pipeline, WorkKind.PostFollowUpCapture, null, null, 0, 0, Now);
        var completed = SourceSummaryRules.Stage(pipeline, WorkKind.PostFollowUpCapture, Run(RunStatus.Completed), null, 3, 2, Now);

        SourceSummaryRules.Attention([Section(pipeline, empty)], Calm, null, 0, null, Now).Should().BeEmpty();
        SourceSummaryRules.Attention([Section(pipeline, completed)], Calm, null, 0, null, Now).Should().BeEmpty();
    }

    private static SourcePostFollowUpCaptureModel Run(RunStatus status) => new()
    {
        RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), At = Now.AddHours(-1), Status = status, NewPosts = 0, Found = 0,
    };

    private static SourceSummarySectionModel Section(PipelineModel pipeline, SourceStageSummaryModel stage) => new()
    {
        PipelineId = pipeline.Id, Name = "Whole site", Subscribers = 0, Stages = [stage],
    };

    private static PipelineModel Pipeline() => new()
    {
        Id = Guid.NewGuid(), ContainerId = Guid.NewGuid(), SourceId = Guid.NewGuid(), ScopeKey = PipelineConstants.WholeScopeKey,
        Scope = new PipelineScope(), State = PipelineState.Active, Pinned = false, Ai = AiMode.Off, Limits = new PipelineLimits(),
        Steps = new Dictionary<string, StepOverride>(), Schedules = [], CreatedAtUtc = Now,
    };
}
