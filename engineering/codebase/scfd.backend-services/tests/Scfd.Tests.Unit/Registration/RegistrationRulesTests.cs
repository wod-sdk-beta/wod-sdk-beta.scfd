using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Registration;

/// <summary>The registry's pure rules.</summary>
public sealed class RegistrationRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(" Events ", "events")]
    [InlineData("haven-supply", "haven-supply")]
    [InlineData("a1", "a1")]
    public void NormalizeSlug_ShouldTrimAndLowercase_WhenTheSlugIsWellFormed(string slug, string expected)
    {
        TenantSlug.Normalize(slug).Should().Be(expected);
        SlugError(slug).Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("trailing-")]
    [InlineData("dot.ted")]
    public void NormalizeSlug_ShouldFail_WhenTheSlugIsMalformed(string slug)
    {
        SlugError(slug).Should().NotBeNull();
    }

    [Fact]
    public void NormalizeSlug_ShouldFail_WhenTheSlugIsTooLong()
    {
        SlugError(new string('a', 64)).Should().NotBeNull();
        SlugError(new string('a', 63)).Should().BeNull();
    }

    [Fact]
    public void CanonicalScopeKey_ShouldBeTheWholeContentSourceKey_WhenTheScopeIsEmpty()
    {
        PipelineScopes.KeyOf(null).Should().Be(PipelineConstants.WholeScopeKey);
        PipelineScopes.KeyOf(new PipelineScope()).Should().Be(PipelineConstants.WholeScopeKey);
    }

    [Fact]
    public void CanonicalScopeKey_ShouldSortTheQueryAndParametersAndDropTheFragment_WhenAUrlAndParametersAreGiven()
    {
        var key = PipelineScopes.KeyOf(new PipelineScope
        {
            Url = "HTTPS://OLX.uz:443/list?b=2&a=1#top",
            Parameters = new Dictionary<string, string> { ["z"] = " last ", ["city"] = "tashkent" },
        });

        key.Should().Be("url=" + Uri.EscapeDataString("https://olx.uz/list?a=1&b=2") + "&city=tashkent&z=last");
    }

    [Theory]
    [InlineData("ftp://example.com/x")]
    [InlineData("/relative/path")]
    public void CanonicalScopeKey_ShouldFail_WhenTheUrlIsNotAbsoluteHttp(string url)
    {
        RegistrationRules.ValidateScope(new PipelineScope { Url = url }).Should().NotBeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldAcceptOneRowPerKind_WhenEachModeHasItsSpec()
    {
        RegistrationRules.ValidateSchedules(
        [
            new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5) },
            new ScheduleDeclaration { Type = WorkType.Refresh, ModeType = ScheduleModeType.Cron, Cron = "0 3 * * 1", TimeZone = "UTC" },
            new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Adaptive, Every = TimeSpan.FromHours(1), MaxEvery = TimeSpan.FromDays(1) },
            new ScheduleDeclaration { Type = WorkType.Metrics, ModeType = ScheduleModeType.Manual },
        ], Now).Should().BeNull();
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture)]
    [InlineData(WorkType.PostFollowUpCapture)]
    public void ScheduleSet_ShouldRefuseCaptureBesidePostFollowUpCaptureStages(WorkType stageKind)
    {
        var capture = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) };
        var staged = capture with { Type = stageKind, Stage = new() { BatchSize = 5 } };
        var check = capture with { Type = WorkType.Check };
        var process = staged with { Type = WorkType.PostContentProcessing };

        (RegistrationRules.ValidateSchedules([capture, staged, check, process], Now)?.Message)
            .Should().Be("A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.");
        RegistrationRules.ValidateSchedules([capture, staged with { IsEnabled = false }, check, process], Now).Should().BeNull();
        RegistrationRules.ValidateSchedules([capture with { IsEnabled = false }, staged, check, process], Now).Should().BeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldFail_WhenAnIntervalCarriesACron()
    {
        RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Cron = "* * * * *" }], Now)
            .Should().NotBeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldFail_WhenTheWindowOpensAndClosesTogether()
    {
        RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Manual, Window = new ScheduleWindow { Start = new TimeOnly(2, 0), End = new TimeOnly(2, 0) } }], Now)
            .Should().NotBeNull();
    }

    [Theory]
    [InlineData("61 * * * *")]
    [InlineData("0 25 * * *")]
    [InlineData("a b c d e")]
    [InlineData("60 0 * * * *")]
    public void ValidateSchedules_ShouldRefuseACronThatDoesNotParse_WhenItHasFiveOrSixFields(string cron)
    {
        var error = RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Cron, Cron = cron, Stage = new() { BatchSize = 1 } }], now: Now);

        (error?.Message).Should().Be($"The Post FollowUp Capture schedule's cron expression '{cron}' cannot be read.");
    }

    [Fact]
    public void ValidateSchedules_ShouldRefuseACronWithNoSlotInsideItsWindow_EvenWhileTheRowIsDisabled()
    {
        var schedule = new ScheduleDeclaration
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Cron, Cron = "0 3 * * *", TimeZone = "Asia/Tashkent", Stage = new(),
            Window = new ScheduleWindow { Start = new TimeOnly(9, 0), End = new TimeOnly(17, 0) },
        };
        const string expected = "The Post Preview Capture schedule never falls due: its cron expression '0 3 * * *' names no time inside its daily window.";

        (RegistrationRules.ValidateSchedules([schedule], now: Now)?.Message).Should().Be(expected);
        (RegistrationRules.ValidateSchedules([schedule with { IsEnabled = false }], now: Now)?.Message).Should().Be(expected);
        RegistrationRules.ValidateSchedules([schedule with { Cron = "0 10 * * *" }], now: Now).Should().BeNull();
        RegistrationRules.ValidateSchedules([schedule with { ModeType = ScheduleModeType.Manual, Cron = null }], now: Now).Should().BeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldRefuseACronWhoseDateNeverOccurs()
    {
        (RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Type = WorkType.Refresh, ModeType = ScheduleModeType.Cron, Cron = "0 0 30 2 *", TimeZone = "UTC" }], now: Now)?.Message)
            .Should().Be("The refresh schedule never falls due: its cron expression '0 0 30 2 *' names no time that occurs.");
        RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Type = WorkType.Refresh, ModeType = ScheduleModeType.Cron, Cron = "0 0 29 2 *", TimeZone = "UTC" }], now: Now)
            .Should().BeNull("a leap day still occurs");
    }

    [Fact]
    public void ValidatePipeline_ShouldRefuseACronWithNoSlot_AsTheDeclarationDoes()
    {
        var declaration = new PipelineDeclaration
        {
            ContentSourceId = Guid.NewGuid(),
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 0 31 4 *", TimeZone = "UTC" }],
        };

        (RegistrationRules.ValidatePipeline(declaration, now: Now)?.Message)
            .Should().Be("The check schedule never falls due: its cron expression '0 0 31 4 *' names no time that occurs.");
    }

    [Fact]
    public void ValidateSchedules_ShouldRefuseCatalogUrlOverrides()
    {
        var error = RegistrationRules.ValidateSchedules(
            [new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual,
                Stage = new() { BatchSize = 1, CatalogUrl = "https://catalog.example.test/alternate" } }], Now);

        (error?.Message).Should().Be("Discovery entry points come from the content source catalog.");
    }

    [Theory]
    [InlineData(WorkType.PostFollowUpCapture, PipelineConstants.MaxPostFollowUpCaptureBatch)]
    [InlineData(WorkType.PostContentProcessing, PipelineConstants.MaxItemsCap)]
    public void ValidateSchedules_ShouldEnforceTheStageBatchBoundsForEachKind(WorkType kind, int cap)
    {
        var schedule = new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = cap } };

        RegistrationRules.ValidateSchedules([schedule], Now).Should().BeNull();
        foreach (int batch in new[] { 0, cap + 1 })
        {
            var error = RegistrationRules.ValidateSchedules([schedule with { Stage = new() { BatchSize = batch } }], Now);
            (error?.Message).Should().Be($"The {(kind == WorkType.PostFollowUpCapture ? "Post FollowUp Capture" : "Post Content Processing")} batch size must be 1–{cap}.");
        }
    }

    [Fact]
    public void ValidateSchedules_ShouldHoldTheStageBatchLimitsAsDocumented()
    {
        PipelineConstants.MaxPostFollowUpCaptureBatch.Should().Be(500);
        PipelineConstants.MaxItemsCap.Should().Be(2000);
        var postFollowUpCapture = new ScheduleDeclaration { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 500 } };

        RegistrationRules.ValidateSchedules([postFollowUpCapture], Now).Should().BeNull();
        (RegistrationRules.ValidateSchedules([postFollowUpCapture with { Stage = new() { BatchSize = 501 } }], Now)?.Message)
            .Should().Be("The Post FollowUp Capture batch size must be 1–500.");
        RegistrationRules.ValidateSchedules([postFollowUpCapture with { Type = WorkType.PostContentProcessing, Stage = new() { BatchSize = 2000 } }], Now).Should().BeNull();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(250, true)]
    [InlineData(PipelineConstants.MaxGapMs, true)]
    [InlineData(-1, false)]
    [InlineData(PipelineConstants.MaxGapMs + 1, false)]
    public void ValidateSchedules_ShouldBoundTheRequestGapOfPostPreviewCaptureAndPostFollowUpCapture(int gapMs, bool valid)
    {
        foreach (var kind in new[] { WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture })
        {
            var schedule = new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 5, GapMs = gapMs } };

            var error = RegistrationRules.ValidateSchedules([schedule], Now);
            if (valid)
                error.Should().BeNull(kind.ToString());
            else
                (error?.Message).Should().Be("The request gap must be 0–60000 ms.", kind.ToString());
        }
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(PipelineConstants.MaxParallel, true)]
    [InlineData(0, false)]
    [InlineData(PipelineConstants.MaxParallel + 1, false)]
    public void ValidateSchedules_ShouldBoundTheParallelFetchesOfAPostFollowUpCaptureStage(int parallel, bool valid)
    {
        var schedule = new ScheduleDeclaration { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 5, Parallel = parallel } };

        var error = RegistrationRules.ValidateSchedules([schedule], Now);
        if (valid)
            error.Should().BeNull();
        else
            (error?.Message).Should().Be("Parallel fetches must be 1–16.");
    }

    [Theory]
    [InlineData(WorkType.PostFollowUpCapture, nameof(PipelineStageOptions.WalkType))]
    [InlineData(WorkType.PostContentProcessing, nameof(PipelineStageOptions.WalkType))]
    [InlineData(WorkType.PostPreviewCapture, nameof(PipelineStageOptions.Parallel))]
    [InlineData(WorkType.PostContentProcessing, nameof(PipelineStageOptions.Parallel))]
    [InlineData(WorkType.PostContentProcessing, nameof(PipelineStageOptions.GapMs))]
    [InlineData(WorkType.Capture, nameof(PipelineStageOptions.GapMs))]
    [InlineData(WorkType.Check, nameof(PipelineStageOptions.Parallel))]
    public void ValidateSchedules_ShouldRefuseTheWalkTheGapAndParallelFetchesOnTheWrongKind(WorkType kind, string setting)
    {
        var options = setting switch
        {
            nameof(PipelineStageOptions.WalkType) => new PipelineStageOptions { BatchSize = 5, WalkType = DiscoveryWalkType.Full },
            nameof(PipelineStageOptions.Parallel) => new PipelineStageOptions { BatchSize = 5, Parallel = 2 },
            nameof(PipelineStageOptions.GapMs) => new PipelineStageOptions { BatchSize = 5, GapMs = 250 },
            _ => throw new ArgumentOutOfRangeException(nameof(setting)),
        };
        var schedule = new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Manual, Stage = options };

        (RegistrationRules.ValidateSchedules([schedule], Now)?.Message).Should().Be("These stage settings do not apply to this work kind.");
    }

    [Fact]
    public void ValidateSchedules_ShouldAcceptEachWalkOnAPostPreviewCaptureStage()
    {
        foreach (var walk in Enum.GetValues<DiscoveryWalkType>())
            RegistrationRules.ValidateSchedules(
                [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1, WalkType = walk } }], Now)
                .Should().BeNull(walk.ToString());
    }

    [Theory]
    [InlineData(ScheduleModeType.Interval)]
    [InlineData(ScheduleModeType.Adaptive)]
    public void ValidateSchedules_ShouldLetOnlyAPostFollowUpCaptureStageRunEveryFifteenSeconds(ScheduleModeType mode)
    {
        ScheduleDeclaration Row(WorkType kind, int seconds)
        {
            return new()
            {
                Type = kind, ModeType = mode, Every = TimeSpan.FromSeconds(seconds), MaxEvery = TimeSpan.FromHours(1),
                Stage = kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture ? new() { BatchSize = 5 } : null,
            };
        }

        RegistrationRules.ValidateSchedules([Row(WorkType.PostFollowUpCapture, 15)], Now).Should().BeNull();
        RegistrationRules.ValidateSchedules([Row(WorkType.PostFollowUpCapture, 14)], Now).Should().NotBeNull();
        foreach (var kind in new[] { WorkType.Capture, WorkType.PostPreviewCapture, WorkType.Check, WorkType.Refresh })
            RegistrationRules.ValidateSchedules([Row(kind, 15)], Now).Should().NotBeNull(kind.ToString());
        RegistrationRules.ValidateSchedules([Row(WorkType.PostPreviewCapture, 300)], Now).Should().BeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldNameTheFloorOfEachKindInItsMessage()
    {
        ScheduleDeclaration Interval(WorkType kind, int seconds)
        {
            return new()
            {
                Type = kind, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromSeconds(seconds),
                Stage = kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture ? new() { BatchSize = 5 } : null,
            };
        }

        (RegistrationRules.ValidateSchedules([Interval(WorkType.PostFollowUpCapture, 14)], Now)?.Message)
            .Should().Be("A Post FollowUp Capture interval schedule runs every 15 seconds or more.");
        foreach (var kind in new[] { WorkType.Capture, WorkType.PostPreviewCapture })
            (RegistrationRules.ValidateSchedules([Interval(kind, 15)], Now)?.Message)
                .Should().Be("An interval schedule runs every 5 minutes or more.", kind.ToString());
        PipelineConstants.MinIntervalFor(WorkType.PostFollowUpCapture).Should().Be(TimeSpan.FromSeconds(15));
        PipelineConstants.MinIntervalFor(WorkType.Capture).Should().Be(PipelineConstants.MinInterval);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(PipelineConstants.MaxPagesCap + 1)]
    public void ValidateSchedules_ShouldIgnoreDiscoveryBatchSize(int batchSize)
    {
        var schedule = new ScheduleDeclaration
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual,
            Stage = new() { BatchSize = batchSize },
        };

        RegistrationRules.ValidateSchedules([schedule], Now).Should().BeNull();
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture, nameof(PipelineStageOptions.TitleContains))]
    [InlineData(WorkType.PostPreviewCapture, nameof(PipelineStageOptions.PublishedSinceUtc))]
    [InlineData(WorkType.PostPreviewCapture, nameof(PipelineStageOptions.Model))]
    [InlineData(WorkType.PostPreviewCapture, nameof(PipelineStageOptions.PromptVersion))]
    [InlineData(WorkType.PostFollowUpCapture, nameof(PipelineStageOptions.TitleContains))]
    [InlineData(WorkType.PostFollowUpCapture, nameof(PipelineStageOptions.PublishedSinceUtc))]
    [InlineData(WorkType.PostFollowUpCapture, nameof(PipelineStageOptions.Model))]
    [InlineData(WorkType.PostFollowUpCapture, nameof(PipelineStageOptions.PromptVersion))]
    public void ValidateSchedules_ShouldRefuseProcessSettingsOnOtherStages(WorkType kind, string setting)
    {
        var options = new PipelineStageOptions { BatchSize = 1 };
        options = setting switch
        {
            nameof(PipelineStageOptions.TitleContains) => options with { TitleContains = "fixtures" },
            nameof(PipelineStageOptions.PublishedSinceUtc) => options with { PublishedSinceUtc = Now },
            nameof(PipelineStageOptions.Model) => options with { Processor = "fixture-processor@1", Model = "fixture-model" },
            nameof(PipelineStageOptions.PromptVersion) => options with { Processor = "fixture-processor@1", PromptVersion = 1 },
            _ => throw new ArgumentOutOfRangeException(nameof(setting)),
        };
        var schedule = new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Manual, Stage = options };

        var error = RegistrationRules.ValidateSchedules([schedule], Now, _ => true);
        (error?.Message).Should().Be("These stage settings do not apply to this work kind.");
        RegistrationRules.ValidateSchedules([schedule with { Type = WorkType.PostContentProcessing }], Now, _ => true).Should().BeNull();
    }

    [Theory]
    [InlineData(null, "fixture-model", "The saved-reading processor does not use a model; select a model processor.")]
    [InlineData("saved-reading@1", "fixture-model", "The saved-reading processor does not use a model; select a model processor.")]
    [InlineData("legacy-model", null, "Select a registered capture processor.")]
    [InlineData("fixture-processor@1", "fixture-model", null)]
    [InlineData("saved-reading@1", null, null)]
    public void ValidateSchedules_ShouldRunAModelOnlyThroughARegisteredModelProcessor(
        string? processor,
        string? model,
        string? expected)
    {
        var schedule = new ScheduleDeclaration
        {
            Type = WorkType.PostContentProcessing, ModeType = ScheduleModeType.Manual,
            Stage = new() { BatchSize = 1, Processor = processor, Model = model },
        };

        var error = RegistrationRules.ValidateSchedules([schedule], Now, key => key == "fixture-processor@1");
        (error?.Message).Should().Be(expected);
    }

    [Fact]
    public void ValidateStepOverrides_ShouldAcceptALaneAndACap_WhenBothAreWellFormed()
    {
        StepsError(new Dictionary<string, StepOverride>
        {
            ["contact"] = new() { IsEnabled = true, Lane = "olx-contact", MaxUsdPerMonth = 5 },
        }).Should().BeNull();
    }

    [Fact]
    public void ValidateStepOverrides_ShouldFail_WhenTheMonthlyCapIsNegative()
    {
        StepsError(new Dictionary<string, StepOverride> { ["detail"] = new() { MaxUsdPerMonth = -1 } })
            .Should().NotBeNull();
    }

    [Fact]
    public void ValidateStepOverrides_ShouldFail_WhenTheLaneIsMalformed()
    {
        StepsError(new Dictionary<string, StepOverride> { ["detail"] = new() { Lane = "Lane One" } })
            .Should().NotBeNull();
    }

    [Fact]
    public void ValidateLimits_ShouldFail_WhenABudgetIsNotPositive()
    {
        RegistrationRules.ValidateLimits(new PipelineLimits { MaxDuration = TimeSpan.Zero }).Should().NotBeNull();
        RegistrationRules.ValidateLimits(new PipelineLimits { MaxProbes = -1 }).Should().NotBeNull();
        RegistrationRules.ValidateLimits(new PipelineLimits { MaxPages = 100, MaxItems = 2000 }).Should().BeNull();
    }

    [Fact]
    public void ValidateApiKeyIssue_ShouldAcceptEveryTenantScope_WhenNoOperatorScopeIsAsked()
    {
        RequestValidators.ApiKeyIssue(Now).Check(new ApiKeyIssue { Name = "all", Scopes = ScfdScopeConstants.TenantScopes }).Should().BeNull();
    }

    private static AppError? SlugError(string slug)
    {
        return RequestValidators.Tenant.Check(new TenantRegistration { Slug = slug, Name = "Tenant" });
    }

    private static AppError? StepsError(IReadOnlyDictionary<string, StepOverride> steps)
    {
        return RegistrationRules.ValidatePipeline(new PipelineDeclaration { ContentSourceId = Guid.NewGuid(), Steps = steps }, Now);
    }
}
