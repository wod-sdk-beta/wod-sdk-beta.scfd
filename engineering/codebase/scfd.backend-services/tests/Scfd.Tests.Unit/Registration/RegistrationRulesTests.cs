using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace Scfd.Tests.Unit.Registration;

/// <summary>The registry's pure rules: normalization of slugs, handles and scopes, and the shape of schedules, steps and
/// limits. Store-backed rules are conformance's.</summary>
public sealed class RegistrationRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(" Events ", "events")]
    [InlineData("haven-supply", "haven-supply")]
    [InlineData("a1", "a1")]
    public void NormalizeSlug_ShouldTrimAndLowercase_WhenTheSlugIsWellFormed(string slug, string expected)
    {
        RegistrationRules.NormalizeSlug(slug).Slug.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("trailing-")]
    [InlineData("dot.ted")]
    public void NormalizeSlug_ShouldFail_WhenTheSlugIsMalformed(string slug)
    {
        RegistrationRules.NormalizeSlug(slug).Error.Should().NotBeNull();
    }

    [Fact]
    public void NormalizeSlug_ShouldFail_WhenTheSlugIsTooLong()
    {
        RegistrationRules.NormalizeSlug(new string('a', 64)).Error.Should().NotBeNull();
    }

    [Theory]
    [InlineData(PostSourceFamily.Site, "https://Afisha.UZ/ru/events?x=1", "afisha.uz")]
    [InlineData(PostSourceFamily.Feed, "mstar.uz/feed.xml", "mstar.uz")]
    [InlineData(PostSourceFamily.Listing, "olx.uz:443", "olx.uz")]
    [InlineData(PostSourceFamily.Page, "пример.рф", "xn--e1afmkfd.xn--p1ai")]
    [InlineData(PostSourceFamily.Telegram, "https://t.me/s/Uybor/120", "tg:uybor")]
    [InlineData(PostSourceFamily.Telegram, "tg:afishauz", "tg:afishauz")]
    [InlineData(PostSourceFamily.Instagram, "@Ocharo.Brand", "ocharo.brand")]
    public void NormalizeHandle_ShouldKeepTheFamilysIdentity_WhenTheHandleIsWellFormed(PostSourceFamily family, string handle, string expected)
    {
        RegistrationRules.NormalizeHandle(family, handle).Handle.Should().Be(expected);
    }

    [Theory]
    [InlineData(PostSourceFamily.Site, "not a host")]
    [InlineData(PostSourceFamily.Telegram, "@abc")]
    [InlineData(PostSourceFamily.X, "two words")]
    [InlineData(PostSourceFamily.Page, "   ")]
    public void NormalizeHandle_ShouldFail_WhenTheHandleIsMalformed(PostSourceFamily family, string handle)
    {
        RegistrationRules.NormalizeHandle(family, handle).Error.Should().NotBeNull();
    }

    [Fact]
    public void CanonicalScopeKey_ShouldBeTheWholePostSourceKey_WhenTheScopeIsEmpty()
    {
        RegistrationRules.CanonicalScopeKey(null).ScopeKey.Should().Be(PipelineConstants.WholeScopeKey);
        RegistrationRules.CanonicalScopeKey(new PipelineScope()).ScopeKey.Should().Be(PipelineConstants.WholeScopeKey);
    }

    [Fact]
    public void CanonicalScopeKey_ShouldSortTheQueryAndParametersAndDropTheFragment_WhenAUrlAndParametersAreGiven()
    {
        var key = RegistrationRules.CanonicalScopeKey(new PipelineScope
        {
            Url = "HTTPS://OLX.uz:443/list?b=2&a=1#top",
            Parameters = new Dictionary<string, string> { ["z"] = " last ", ["city"] = "tashkent" },
        }).ScopeKey;

        key.Should().Be("url=" + Uri.EscapeDataString("https://olx.uz/list?a=1&b=2") + "&city=tashkent&z=last");
    }

    [Theory]
    [InlineData("ftp://example.com/x")]
    [InlineData("/relative/path")]
    public void CanonicalScopeKey_ShouldFail_WhenTheUrlIsNotAbsoluteHttp(string url)
    {
        RegistrationRules.CanonicalScopeKey(new PipelineScope { Url = url }).Error.Should().NotBeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldAcceptOneRowPerKind_WhenEachModeHasItsSpec()
    {
        RegistrationRules.ValidateSchedules(
        [
            new ScheduleDeclaration { Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromMinutes(5) },
            new ScheduleDeclaration { Kind = WorkKind.Refresh, Mode = ScheduleMode.Cron, Cron = "0 3 * * 1", TimeZone = "UTC" },
            new ScheduleDeclaration { Kind = WorkKind.Check, Mode = ScheduleMode.Adaptive, Every = TimeSpan.FromHours(1), MaxEvery = TimeSpan.FromDays(1) },
            new ScheduleDeclaration { Kind = WorkKind.Metrics, Mode = ScheduleMode.Manual },
        ]).Should().BeNull();
    }

    [Theory]
    [InlineData(WorkKind.PostPreviewCapture)]
    [InlineData(WorkKind.PostFollowUpCapture)]
    public void ScheduleSet_ShouldRefuseCaptureBesidePostFollowUpCaptureStages(WorkKind stageKind)
    {
        var capture = new ScheduleDeclaration { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(6) };
        var staged = capture with { Kind = stageKind, Stage = new() { BatchSize = 5 } };
        var check = capture with { Kind = WorkKind.Check };
        var process = staged with { Kind = WorkKind.PostContentProcessing };

        RegistrationRules.ValidateSchedules([capture, staged, check, process])?.Message
            .Should().Be("A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.");
        RegistrationRules.ValidateSchedules([capture, staged with { IsEnabled = false }, check, process]).Should().BeNull();
        RegistrationRules.ValidateSchedules([capture with { IsEnabled = false }, staged, check, process]).Should().BeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldFail_WhenAnIntervalCarriesACron()
    {
        RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1), Cron = "* * * * *" }])
            .Should().NotBeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldFail_WhenTheWindowOpensAndClosesTogether()
    {
        RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Kind = WorkKind.Capture, Mode = ScheduleMode.Manual, Window = new ScheduleWindow { Start = new TimeOnly(2, 0), End = new TimeOnly(2, 0) } }])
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
            [new ScheduleDeclaration { Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Cron, Cron = cron, Stage = new() }], now: Now);

        (error?.Message).Should().Be($"The Post FollowUp Capture schedule's cron expression '{cron}' cannot be read.");
    }

    [Fact]
    public void ValidateSchedules_ShouldRefuseACronWithNoSlotInsideItsWindow_EvenWhileTheRowIsDisabled()
    {
        var schedule = new ScheduleDeclaration
        {
            Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Cron, Cron = "0 3 * * *", TimeZone = "Asia/Tashkent", Stage = new(),
            Window = new ScheduleWindow { Start = new TimeOnly(9, 0), End = new TimeOnly(17, 0) },
        };
        const string expected = "The Post Preview Capture schedule never falls due: its cron expression '0 3 * * *' names no time inside its daily window.";

        (RegistrationRules.ValidateSchedules([schedule], now: Now)?.Message).Should().Be(expected);
        (RegistrationRules.ValidateSchedules([schedule with { IsEnabled = false }], now: Now)?.Message).Should().Be(expected);
        RegistrationRules.ValidateSchedules([schedule with { Cron = "0 10 * * *" }], now: Now).Should().BeNull();
        RegistrationRules.ValidateSchedules([schedule with { Mode = ScheduleMode.Manual, Cron = null }], now: Now).Should().BeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldRefuseACronWhoseDateNeverOccurs()
    {
        (RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Kind = WorkKind.Refresh, Mode = ScheduleMode.Cron, Cron = "0 0 30 2 *", TimeZone = "UTC" }], now: Now)?.Message)
            .Should().Be("The refresh schedule never falls due: its cron expression '0 0 30 2 *' names no time that occurs.");
        RegistrationRules.ValidateSchedules(
            [new ScheduleDeclaration { Kind = WorkKind.Refresh, Mode = ScheduleMode.Cron, Cron = "0 0 29 2 *", TimeZone = "UTC" }], now: Now)
            .Should().BeNull("a leap day still occurs");
    }

    [Fact]
    public void ValidatePipeline_ShouldRefuseACronWithNoSlot_AsTheDeclarationDoes()
    {
        var declaration = new PipelineDeclaration
        {
            PostSourceId = Guid.NewGuid(),
            Schedules = [new ScheduleDeclaration { Kind = WorkKind.Check, Mode = ScheduleMode.Cron, Cron = "0 0 31 4 *", TimeZone = "UTC" }],
        };

        (RegistrationRules.ValidatePipeline(declaration, now: Now)?.Message)
            .Should().Be("The check schedule never falls due: its cron expression '0 0 31 4 *' names no time that occurs.");
    }

    [Fact]
    public void ValidateSchedules_ShouldRefuseCatalogUrlOverrides()
    {
        var error = RegistrationRules.ValidateSchedules(
            [new() { Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Manual,
                Stage = new() { BatchSize = 1, CatalogUrl = "https://catalog.example.test/alternate" } }]);

        (error?.Message).Should().Be("Discovery entry points come from the source catalog.");
    }

    [Theory]
    [InlineData(WorkKind.PostFollowUpCapture, PipelineConstants.MaxPostFollowUpCaptureBatch)]
    [InlineData(WorkKind.PostContentProcessing, PipelineConstants.MaxItemsCap)]
    public void ValidateSchedules_ShouldEnforceTheStageBatchBoundsForEachKind(WorkKind kind, int cap)
    {
        var schedule = new ScheduleDeclaration { Kind = kind, Mode = ScheduleMode.Manual, Stage = new() { BatchSize = cap } };

        RegistrationRules.ValidateSchedules([schedule]).Should().BeNull();
        foreach (int batch in new[] { 0, cap + 1 })
        {
            var error = RegistrationRules.ValidateSchedules([schedule with { Stage = new() { BatchSize = batch } }]);
            (error?.Message).Should().Be($"The {(kind == WorkKind.PostFollowUpCapture ? "Post FollowUp Capture" : "Post Content Processing")} batch size must be 1–{cap}.");
        }
    }

    [Fact]
    public void ValidateSchedules_ShouldHoldTheStageBatchLimitsAsDocumented()
    {
        PipelineConstants.MaxPostFollowUpCaptureBatch.Should().Be(500);
        PipelineConstants.MaxItemsCap.Should().Be(2000);
        var postFollowUpCapture = new ScheduleDeclaration { Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Manual, Stage = new() { BatchSize = 500 } };

        RegistrationRules.ValidateSchedules([postFollowUpCapture]).Should().BeNull();
        (RegistrationRules.ValidateSchedules([postFollowUpCapture with { Stage = new() { BatchSize = 501 } }])?.Message)
            .Should().Be("The Post FollowUp Capture batch size must be 1–500.");
        RegistrationRules.ValidateSchedules([postFollowUpCapture with { Kind = WorkKind.PostContentProcessing, Stage = new() { BatchSize = 2000 } }]).Should().BeNull();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(250, true)]
    [InlineData(PipelineConstants.MaxGapMs, true)]
    [InlineData(-1, false)]
    [InlineData(PipelineConstants.MaxGapMs + 1, false)]
    public void ValidateSchedules_ShouldBoundTheRequestGapOfPostPreviewCaptureAndPostFollowUpCapture(int gapMs, bool valid)
    {
        foreach (var kind in new[] { WorkKind.PostPreviewCapture, WorkKind.PostFollowUpCapture })
        {
            var schedule = new ScheduleDeclaration { Kind = kind, Mode = ScheduleMode.Manual, Stage = new() { BatchSize = 5, GapMs = gapMs } };

            var error = RegistrationRules.ValidateSchedules([schedule]);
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
        var schedule = new ScheduleDeclaration { Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Manual, Stage = new() { BatchSize = 5, Parallel = parallel } };

        var error = RegistrationRules.ValidateSchedules([schedule]);
        if (valid)
            error.Should().BeNull();
        else
            (error?.Message).Should().Be("Parallel fetches must be 1–16.");
    }

    [Theory]
    [InlineData(WorkKind.PostFollowUpCapture, nameof(PipelineStageOptions.Walk))]
    [InlineData(WorkKind.PostContentProcessing, nameof(PipelineStageOptions.Walk))]
    [InlineData(WorkKind.PostPreviewCapture, nameof(PipelineStageOptions.Parallel))]
    [InlineData(WorkKind.PostContentProcessing, nameof(PipelineStageOptions.Parallel))]
    [InlineData(WorkKind.PostContentProcessing, nameof(PipelineStageOptions.GapMs))]
    [InlineData(WorkKind.Capture, nameof(PipelineStageOptions.GapMs))]
    [InlineData(WorkKind.Check, nameof(PipelineStageOptions.Parallel))]
    public void ValidateSchedules_ShouldRefuseTheWalkTheGapAndParallelFetchesOnTheWrongKind(WorkKind kind, string setting)
    {
        var options = setting switch
        {
            nameof(PipelineStageOptions.Walk) => new PipelineStageOptions { BatchSize = 5, Walk = DiscoveryWalk.Full },
            nameof(PipelineStageOptions.Parallel) => new PipelineStageOptions { BatchSize = 5, Parallel = 2 },
            nameof(PipelineStageOptions.GapMs) => new PipelineStageOptions { BatchSize = 5, GapMs = 250 },
            _ => throw new ArgumentOutOfRangeException(nameof(setting)),
        };
        var schedule = new ScheduleDeclaration { Kind = kind, Mode = ScheduleMode.Manual, Stage = options };

        (RegistrationRules.ValidateSchedules([schedule])?.Message).Should().Be("These stage settings do not apply to this work kind.");
    }

    [Fact]
    public void ValidateSchedules_ShouldAcceptEachWalkOnAPostPreviewCaptureStage()
    {
        foreach (var walk in Enum.GetValues<DiscoveryWalk>())
            RegistrationRules.ValidateSchedules(
                [new ScheduleDeclaration { Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Manual, Stage = new() { BatchSize = 1, Walk = walk } }])
                .Should().BeNull(walk.ToString());
    }

    [Theory]
    [InlineData(ScheduleMode.Interval)]
    [InlineData(ScheduleMode.Adaptive)]
    public void ValidateSchedules_ShouldLetOnlyAPostFollowUpCaptureStageRunEveryFifteenSeconds(ScheduleMode mode)
    {
        ScheduleDeclaration Row(WorkKind kind, int seconds) => new()
        {
            Kind = kind, Mode = mode, Every = TimeSpan.FromSeconds(seconds), MaxEvery = TimeSpan.FromHours(1),
            Stage = kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture ? new() { BatchSize = 5 } : null,
        };

        RegistrationRules.ValidateSchedules([Row(WorkKind.PostFollowUpCapture, 15)]).Should().BeNull();
        RegistrationRules.ValidateSchedules([Row(WorkKind.PostFollowUpCapture, 14)]).Should().NotBeNull();
        foreach (var kind in new[] { WorkKind.Capture, WorkKind.PostPreviewCapture, WorkKind.Check, WorkKind.Refresh })
            RegistrationRules.ValidateSchedules([Row(kind, 15)]).Should().NotBeNull(kind.ToString());
        RegistrationRules.ValidateSchedules([Row(WorkKind.PostPreviewCapture, 300)]).Should().BeNull();
    }

    [Fact]
    public void ValidateSchedules_ShouldNameTheFloorOfEachKindInItsMessage()
    {
        ScheduleDeclaration Interval(WorkKind kind, int seconds) => new()
        {
            Kind = kind, Mode = ScheduleMode.Interval, Every = TimeSpan.FromSeconds(seconds),
            Stage = kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture ? new() { BatchSize = 5 } : null,
        };

        (RegistrationRules.ValidateSchedules([Interval(WorkKind.PostFollowUpCapture, 14)])?.Message)
            .Should().Be("A Post FollowUp Capture interval schedule runs every 15 seconds or more.");
        foreach (var kind in new[] { WorkKind.Capture, WorkKind.PostPreviewCapture })
            (RegistrationRules.ValidateSchedules([Interval(kind, 15)])?.Message)
                .Should().Be("An interval schedule runs every 5 minutes or more.", kind.ToString());
        PipelineConstants.MinIntervalFor(WorkKind.PostFollowUpCapture).Should().Be(TimeSpan.FromSeconds(15));
        PipelineConstants.MinIntervalFor(WorkKind.Capture).Should().Be(PipelineConstants.MinInterval);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(PipelineConstants.MaxPagesCap + 1)]
    public void ValidateSchedules_ShouldIgnoreDiscoveryBatchSize(int batchSize)
    {
        var schedule = new ScheduleDeclaration
        {
            Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Manual,
            Stage = new() { BatchSize = batchSize },
        };

        RegistrationRules.ValidateSchedules([schedule]).Should().BeNull();
    }

    [Theory]
    [InlineData(WorkKind.PostPreviewCapture, nameof(PipelineStageOptions.TitleContains))]
    [InlineData(WorkKind.PostPreviewCapture, nameof(PipelineStageOptions.PublishedSinceUtc))]
    [InlineData(WorkKind.PostPreviewCapture, nameof(PipelineStageOptions.Model))]
    [InlineData(WorkKind.PostPreviewCapture, nameof(PipelineStageOptions.PromptVersion))]
    [InlineData(WorkKind.PostFollowUpCapture, nameof(PipelineStageOptions.TitleContains))]
    [InlineData(WorkKind.PostFollowUpCapture, nameof(PipelineStageOptions.PublishedSinceUtc))]
    [InlineData(WorkKind.PostFollowUpCapture, nameof(PipelineStageOptions.Model))]
    [InlineData(WorkKind.PostFollowUpCapture, nameof(PipelineStageOptions.PromptVersion))]
    public void ValidateSchedules_ShouldRefuseProcessSettingsOnOtherStages(WorkKind kind, string setting)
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
        var schedule = new ScheduleDeclaration { Kind = kind, Mode = ScheduleMode.Manual, Stage = options };

        var error = RegistrationRules.ValidateSchedules([schedule], _ => true);
        (error?.Message).Should().Be("These stage settings do not apply to this work kind.");
        RegistrationRules.ValidateSchedules([schedule with { Kind = WorkKind.PostContentProcessing }], _ => true).Should().BeNull();
    }

    [Theory]
    [InlineData(null, "fixture-model", "The saved-reading processor does not use a model; select a model processor.")]
    [InlineData("saved-reading@1", "fixture-model", "The saved-reading processor does not use a model; select a model processor.")]
    [InlineData("legacy-model", null, "Select a registered capture processor.")]
    [InlineData("fixture-processor@1", "fixture-model", null)]
    [InlineData("saved-reading@1", null, null)]
    public void ValidateSchedules_ShouldRunAModelOnlyThroughARegisteredModelProcessor(string? processor, string? model, string? expected)
    {
        var schedule = new ScheduleDeclaration
        {
            Kind = WorkKind.PostContentProcessing, Mode = ScheduleMode.Manual,
            Stage = new() { BatchSize = 1, Processor = processor, Model = model },
        };

        var error = RegistrationRules.ValidateSchedules([schedule], key => key == "fixture-processor@1");
        (error?.Message).Should().Be(expected);
    }

    [Fact]
    public void ValidateStepOverrides_ShouldAcceptALaneAndACap_WhenBothAreWellFormed()
    {
        RegistrationRules.ValidateStepOverrides(new Dictionary<string, StepOverride>
        {
            ["contact"] = new() { IsEnabled = true, Lane = "olx-contact", MaxUsdPerMonth = 5 },
        }).Should().BeNull();
    }

    [Fact]
    public void ValidateStepOverrides_ShouldFail_WhenTheMonthlyCapIsNegative()
    {
        RegistrationRules.ValidateStepOverrides(new Dictionary<string, StepOverride> { ["detail"] = new() { MaxUsdPerMonth = -1 } })
            .Should().NotBeNull();
    }

    [Fact]
    public void ValidateStepOverrides_ShouldFail_WhenTheLaneIsMalformed()
    {
        RegistrationRules.ValidateStepOverrides(new Dictionary<string, StepOverride> { ["detail"] = new() { Lane = "Lane One" } })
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
    public void ValidateCapabilityPolicy_ShouldFail_WhenACapIsNegativeOrALaneMalformed()
    {
        RegistrationRules.ValidateCapabilityPolicy(new CapabilityPolicy { MonthUsd = -1 }).Should().NotBeNull();
        RegistrationRules.ValidateCapabilityPolicy(new CapabilityPolicy { Defaults = new StepCapabilityPolicy { MaxUsdPerMonth = -1 } })
            .Should().NotBeNull();
        RegistrationRules.ValidateCapabilityPolicy(new CapabilityPolicy
        {
            Steps = new Dictionary<string, StepCapabilityPolicy> { ["detail"] = new() { Lane = "Lane One" } },
        }).Should().NotBeNull();
        RegistrationRules.ValidateCapabilityPolicy(new CapabilityPolicy
        {
            Defaults = new StepCapabilityPolicy { MaxUsdPerMonth = 10 },
            Steps = new Dictionary<string, StepCapabilityPolicy> { ["contact"] = new() { Lane = "contact", MaxUsdPerMonth = 3 } },
            MonthUsd = 30,
        }).Should().BeNull();
    }

    [Fact]
    public void ValidateDeclaredPostSource_ShouldNameTheSourceAndThePublisherNamingRule_WhenNoPublisherIsNamed()
    {
        var error = RegistrationRules.ValidateDeclaredPostSource(DeclaredPostSource() with { PostPublisherId = Guid.Empty }, "olx.uz");

        error!.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Contain("'site/olx.uz'").And.Contain("'publisher-naming'");
    }

    [Fact]
    public void PublisherNotDeclared_ShouldNameTheSourceAndThePublisherNamingRule()
    {
        var error = RegistrationRules.PublisherNotDeclared(PostSourceFamily.Telegram, "tg:anons", Guid.NewGuid());

        error.Type.Should().Be(AppErrorType.NotFound);
        error.Message.Should().Contain("'telegram/tg:anons'").And.Contain("'publisher-naming'");
    }

    [Fact]
    public void ValidateDeclaredPostSource_ShouldNameTheSourceAndTheRobotsIgnoreRule_WhenTheDeclarationIgnoresRobots()
    {
        var error = RegistrationRules.ValidateDeclaredPostSource(DeclaredPostSource() with { RobotsPolicy = RobotsPolicy.Ignore }, "olx.uz");

        error!.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Contain("'site/olx.uz'").And.Contain("'robots-ignore'");
    }

    [Fact]
    public void ValidateDeclaredPostSource_ShouldNameTheSourceAndTheCapabilityPolicyRule_WhenThePolicyIsMalformed()
    {
        var declaration = DeclaredPostSource() with { CapabilityPolicy = new CapabilityPolicy { MonthUsd = -1 } };

        var error = RegistrationRules.ValidateDeclaredPostSource(declaration, "olx.uz");

        error!.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Contain("'site/olx.uz'").And.Contain("'capability-policy'").And.Contain("monthly cap");
    }

    [Fact]
    public void ValidateDeclaredPostSource_ShouldPass_WhenThePublisherIsNamedRobotsAreObeyedAndThePolicyIsWellFormed()
    {
        RegistrationRules.ValidateDeclaredPostSource(DeclaredPostSource(), "olx.uz").Should().BeNull();
        RegistrationRules.ValidateDeclaredPostSource(
            DeclaredPostSource() with { CapabilityPolicy = new CapabilityPolicy { MonthUsd = 30 } }, "olx.uz").Should().BeNull();
    }

    [Fact]
    public void ValidateApiKeyIssue_ShouldAcceptEveryTenantScope_WhenNoOperatorScopeIsAsked()
    {
        RegistrationRules.ValidateApiKeyIssue(new ApiKeyIssue { Name = "all", Scopes = ScfdScopeConstants.TenantScopes }, Now).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void NormalizePostPublisherKey_ShouldFail_WhenTheKeyIsMissingOrBlank(string? key)
    {
        var (value, error) = RegistrationRules.NormalizePostPublisherKey(key);

        value.Should().BeNull();
        error!.Type.Should().Be(AppErrorType.Validation);
    }

    [Theory]
    [InlineData(PostSourcePermission.Open, PipelineState.Active)]
    [InlineData(PostSourcePermission.Granted, PipelineState.Active)]
    [InlineData(PostSourcePermission.Restricted, PipelineState.PendingApproval)]
    public void InitialState_ShouldFollowThePermission_WhenAPipelineIsDeclared(PostSourcePermission permission, PipelineState expected)
    {
        PipelineRules.InitialState(permission).Should().Be(expected);
    }

    private static PostSourceRegistration DeclaredPostSource() => new()
    {
        Family = PostSourceFamily.Site, Handle = "olx.uz", PostPublisherId = Guid.NewGuid(), Posture = PostSourcePosture.OwnFetch,
    };
}
