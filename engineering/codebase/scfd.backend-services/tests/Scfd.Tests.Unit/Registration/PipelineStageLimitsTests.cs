using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace Scfd.Tests.Unit.Registration;

/// <summary>The limits a stage publishes are the ones its validator keeps.</summary>
public sealed class PipelineStageLimitsTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(WorkType.PostFollowUpCapture)]
    [InlineData(WorkType.PostContentProcessing)]
    public void Of_ShouldNameTheLargestBatchTheValidatorTakes(WorkType type)
    {
        int max = PipelineStageLimits.Of(type).MaxBatchSize!.Value;

        Refusal(Row(type, new() { BatchSize = max })).Should().BeNull();
        Refusal(Row(type, new() { BatchSize = max + 1 })).Should().NotBeNull();
    }

    [Fact]
    public void Of_ShouldNameNoBatch_WhenTheStageHasNone()
    {
        PipelineStageLimits.Of(WorkType.PostPreviewCapture).MaxBatchSize.Should().BeNull();
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture)]
    [InlineData(WorkType.PostFollowUpCapture)]
    [InlineData(WorkType.PostContentProcessing)]
    public void Of_ShouldNameTheShortestIntervalTheValidatorTakes(WorkType type)
    {
        int min = PipelineStageLimits.Of(type).MinIntervalSeconds;
        var row = Row(type, new() { BatchSize = 1 }) with { ModeType = ScheduleModeType.Interval };

        Refusal(row with { Every = TimeSpan.FromSeconds(min) }).Should().BeNull();
        Refusal(row with { Every = TimeSpan.FromSeconds(min - 1) }).Should().NotBeNull();
    }

    [Fact]
    public void Of_ShouldNameTheRequestPaceAndTheLengthsTheValidatorTakes()
    {
        var limits = PipelineStageLimits.Of(WorkType.PostFollowUpCapture);
        var capture = new PipelineStageOptions { BatchSize = 1, GapMs = limits.MaxGapMs, Parallel = limits.MaxParallel };
        var process = new PipelineStageOptions { BatchSize = 1, TitleContains = new string('t', limits.MaxTitleFilterLength) };

        Refusal(Row(WorkType.PostFollowUpCapture, capture)).Should().BeNull();
        Refusal(Row(WorkType.PostFollowUpCapture, capture with { GapMs = limits.MaxGapMs + 1 })).Should().NotBeNull();
        Refusal(Row(WorkType.PostFollowUpCapture, capture with { Parallel = limits.MaxParallel + 1 })).Should().NotBeNull();
        Refusal(Row(WorkType.PostContentProcessing, process)).Should().BeNull();
        Refusal(Row(WorkType.PostContentProcessing, process with { TitleContains = process.TitleContains + "t" })).Should().NotBeNull();
        limits.MaxModelLength.Should().Be(PipelineConstants.MaxStageKeyLength);
    }

    private static ScheduleDeclaration Row(WorkType type, PipelineStageOptions stage)
    {
        return new() { Type = type, ModeType = ScheduleModeType.Manual, Stage = stage };
    }

    private static string? Refusal(ScheduleDeclaration row)
    {
        return RegistrationRules.ValidateSchedules([row], Now)?.Message;
    }
}
