using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Unit.Registration;

/// <summary>Checks the path, the code and the operands of each registration rule at its edges.</summary>
public sealed class RequestValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    public static TheoryData<string, string, string?> Tenants => new()
    {
        { "a", "A", null },
        { new string('a', 63), new string('n', 200), null },
        { " " + new string('a', 63) + " ", " " + new string('n', 200) + " ", null },
        { "", "A", "Slug NotEmptyValidator" },
        { "  ", "A", "Slug NotEmptyValidator" },
        { new string('a', 64), "A", "Slug MaximumLengthValidator" },
        { "a_b", "A", "Slug tenants.slug_malformed" },
        { "-a", "A", "Slug tenants.slug_malformed" },
        { "a\0", "A", "Slug tenants.slug_malformed" },
        { "a", " ", "Name NotEmptyValidator" },
        { "a", new string('n', 201), "Name MaximumLengthValidator" },
        { "a", "n\0", "Name StorableTextValidator" },
        { "a", "\ud800", "Name StorableTextValidator" },
    };

    [Theory]
    [MemberData(nameof(Tenants))]
    public void TenantRegistration_ShouldNameTheFieldAndTheCode_AtEachEdge(
        string slug,
        string name,
        string? expected)
    {
        Codes(RequestValidators.Tenant.Check(new TenantRegistration { Slug = slug, Name = name })).Should().Equal(Expect(expected));
    }

    [Fact]
    public void ApiKeyIssue_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var valid = new ApiKeyIssue { Name = "key", Scopes = [ScfdScopeConstants.TenantScopes.First()] };
        var operators = ScfdScopeConstants.OperatorScopes.First();

        Check(valid, null);
        Check(valid with { Name = "" }, "Name NotEmptyValidator");
        Check(valid with { Name = new string('n', ApiKeyConstants.MaxNameLength + 1) }, "Name MaximumLengthValidator");
        Check(valid with { Name = "\0" }, "Name StorableTextValidator");
        Check(valid with { Scopes = [] }, "Scopes api_keys.scopes_missing");
        Check(valid with { Scopes = null! }, "Scopes api_keys.scopes_missing");
        Check(valid with { Scopes = [valid.Scopes[0], operators, "zz", null!] },
            "Scopes[1] api_keys.scope_operator|Scopes[2] api_keys.scope_unknown|Scopes[3] api_keys.scope_unknown");
        Check(valid with { Scopes = [.. Enumerable.Repeat(valid.Scopes[0], 101)] }, "Scopes MaximumCountValidator");
        Check(valid with { ExpiresAtUtc = Now }, "ExpiresAtUtc api_keys.expiry_passed");
        Check(valid with { ExpiresAtUtc = Now.AddTicks(10) }, null);

        static void Check(ApiKeyIssue issue, string? expected)
        {
            Codes(RequestValidators.ApiKeyIssue(Now).Check(issue)).Should().Equal(Expect(expected), issue.ToString());
        }
    }

    [Fact]
    public void PipelineScope_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        static PipelineScope With(params (string Name, string? Value)[] parameters)
        {
            return new() { Parameters = parameters.ToDictionary(pair => pair.Name, pair => pair.Value!) };
        }

        (PipelineScope? Scope, string? Expected)[] cases =
        [
            (null, null),
            (new() { Url = " " }, null),
            (new() { Url = " https://a.example/x " }, null),
            (new() { IsRestrictedToPath = true }, "Scope.Url pipelines.scope_url_missing"),
            (new() { Url = "ftp://a.example" }, "Scope.Url pipelines.scope_url_malformed"),
            (With(("city", null)), null),
            (With((" ", "x"), ("url", "x")), "Scope.Parameters[ ] pipelines.scope_parameter_unnamed|Scope.Parameters[url] pipelines.scope_parameter_reserved"),
            (With((" ", "x")), "Scope.Parameters[ ] pipelines.scope_parameter_unnamed"),
            (With((" url", "x")), "Scope.Parameters[ url] pipelines.scope_parameter_reserved"),
            (With(("city", "a"), (" city", "b")), "Scope.Parameters[ city] pipelines.scope_parameter_repeated"),
            (With(("city", "a\0")), "Scope.Parameters[city] StorableTextValidator"),
            (With(("q", new string('v', PipelineConstants.MaxScopeKeyLength - 2))), null),
            (With(("q", new string('v', PipelineConstants.MaxScopeKeyLength - 1))), "Scope pipelines.scope_too_long"),
        ];

        foreach (var (scope, expected) in cases)
            Codes(Declare(new() { ContentSourceId = Guid.Empty, Scope = scope })).Should().Equal(Expect(expected), scope?.ToString());
    }

    [Fact]
    public void PipelineLimits_ShouldKeepOneVerdictForADeclarationAndAnUpdate_AtEachEdge()
    {
        (PipelineLimits Limits, string? Expected)[] cases =
        [
            (new() { PageSize = 1, MaxPages = 1, MaxItems = 1, MaxRequests = 1, MaxBytes = 1, MaxProbes = 1, MaxDuration = TimeSpan.FromTicks(1) }, null),
            (new() { PageSize = 1000, MaxPages = 100, MaxItems = 2000 }, null),
            (new() { PageSize = 0 }, "Limits.PageSize pipelines.page_size_out_of_range"),
            (new() { PageSize = 1001 }, "Limits.PageSize pipelines.page_size_out_of_range"),
            (new() { MaxPages = 0 }, "Limits.MaxPages pipelines.max_pages_out_of_range"),
            (new() { MaxPages = 101 }, "Limits.MaxPages pipelines.max_pages_out_of_range"),
            (new() { MaxItems = 2001 }, "Limits.MaxItems pipelines.max_items_out_of_range"),
            (new() { MaxRequests = 0, MaxBytes = 0, MaxProbes = -1, MaxDuration = TimeSpan.Zero },
                "Limits.MaxRequests pipelines.run_budget_not_positive|Limits.MaxBytes pipelines.run_budget_not_positive"
                + "|Limits.MaxDuration pipelines.run_budget_not_positive|Limits.MaxProbes pipelines.run_budget_not_positive"),
        ];

        foreach (var (limits, expected) in cases)
        {
            Codes(Declare(new() { ContentSourceId = Guid.Empty, Limits = limits })).Should().Equal(Expect(expected), limits.ToString());
            Codes(RequestValidators.Update().Check(new() { Scope = new(), Schedules = [], Limits = limits })).Should().Equal(Expect(expected), limits.ToString());
        }
    }

    [Fact]
    public void Schedules_ShouldNameTheRowTheFieldAndTheCode_AtEachEdge()
    {
        var hourly = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };
        var cron = hourly with { ModeType = ScheduleModeType.Cron, Every = null, Cron = "0 9 * * *" };
        var adaptive = hourly with { ModeType = ScheduleModeType.Adaptive, MaxEvery = TimeSpan.FromHours(2) };
        var process = hourly with { Type = WorkType.PostContentProcessing, Stage = new() { BatchSize = 1 } };
        var followUp = hourly with { Type = WorkType.PostFollowUpCapture, Stage = new() { BatchSize = 1 } };

        (ScheduleDeclaration[] Rows, string? Expected)[] cases =
        [
            ([hourly], null),
            ([hourly with { Every = TimeSpan.FromMinutes(5) }], null),
            ([hourly with { Every = TimeSpan.FromSeconds(299) }], "Schedules[0].Every schedules.interval_too_short"),
            ([hourly with { Every = null }], "Schedules[0].Every schedules.interval_too_short"),
            ([hourly with { Every = TimeSpan.MaxValue }], null),
            ([hourly with { Cron = "0 9 * * *" }], "Schedules[0].Cron schedules.interval_with_cron"),
            ([hourly, hourly], "Schedules[1].Type schedules.type_repeated"),
            ([hourly, null!], "Schedules[1] NotNullValidator"),
            ([hourly with { Every = null }, null!, process with { Every = null }],
                "Schedules[0].Every schedules.interval_too_short|Schedules[1] NotNullValidator|Schedules[2].Every schedules.interval_too_short"),
            ([.. Enumerable.Repeat(hourly, 8)], "Schedules MaximumCountValidator"),
            ([hourly with { Type = WorkType.Sweep }], "Schedules[0].Type schedules.type_unschedulable"),
            ([hourly with { Type = (WorkType)99 }], "Schedules[0].Type schedules.type_unschedulable"),
            ([hourly with { TimeZone = "Mars/Olympus" }], "Schedules[0].TimeZone schedules.time_zone_unknown"),
            ([hourly with { TimeZone = null! }], "Schedules[0].TimeZone schedules.time_zone_unknown"),
            ([hourly with { Window = new() { Start = new(1, 0), End = new(1, 0) } }], "Schedules[0].Window schedules.window_empty"),
            ([cron], null),
            ([cron with { Every = TimeSpan.FromHours(1) }], "Schedules[0].Every schedules.cron_with_interval"),
            ([cron with { Cron = null }], "Schedules[0].Cron schedules.cron_fields_missing"),
            ([cron with { Cron = "hourly" }], "Schedules[0].Cron schedules.cron_fields_missing"),
            ([cron with { Cron = "99 9 * * *" }], "Schedules[0].Cron schedules.cron_unreadable"),
            ([cron with { Cron = "0 0 30 2 *" }], "Schedules[0].Cron schedules.cron_never_due"),
            ([cron with { Window = new() { Start = new(10, 0), End = new(11, 0) } }], "Schedules[0].Cron schedules.cron_outside_window"),
            ([cron with { Cron = "0 0 30 2 *", TimeZone = "Mars/Olympus" }], "Schedules[0].TimeZone schedules.time_zone_unknown"),
            ([adaptive], null),
            ([adaptive with { MaxEvery = null }], "Schedules[0].MaxEvery schedules.adaptive_range_inverted"),
            ([adaptive with { Every = TimeSpan.FromMinutes(1) }], "Schedules[0].Every schedules.adaptive_interval_too_short"),
            ([adaptive with { Every = null, MaxEvery = null }],
                "Schedules[0].Every schedules.adaptive_interval_too_short|Schedules[0].MaxEvery schedules.adaptive_range_inverted"),
            ([followUp with { Every = TimeSpan.FromSeconds(15) }], null),
            ([followUp with { Every = TimeSpan.FromSeconds(14) }], "Schedules[0].Every schedules.follow_up_interval_too_short"),
            ([followUp with { ModeType = ScheduleModeType.Adaptive, Every = TimeSpan.FromSeconds(14), MaxEvery = TimeSpan.FromHours(1) }],
                "Schedules[0].Every schedules.follow_up_adaptive_interval_too_short"),
            ([hourly, followUp], "Schedules pipelines.schedule_paths_conflict"),
            ([hourly, followUp with { Stage = new() { BatchSize = 1, IsDisabled = true } }], null),
            ([hourly, followUp with { IsEnabled = false }], null),
            ([hourly with { Stage = new() }], "Schedules[0].Stage schedules.stage_setting_foreign"),
            ([hourly with { Stage = new() { CatalogUrl = "https://a.example" } }],
                "Schedules[0].Stage.CatalogUrl schedules.stage_catalog_stated|Schedules[0].Stage schedules.stage_setting_foreign"),
            ([followUp with { Stage = new() { BatchSize = 0 } }], "Schedules[0].Stage.BatchSize schedules.follow_up_batch_out_of_range"),
            ([followUp with { Stage = new() { BatchSize = 500, GapMs = 60000, Parallel = 16 } }], null),
            ([followUp with { Stage = new() { BatchSize = 501, GapMs = 60001, Parallel = 17 } }],
                "Schedules[0].Stage.BatchSize schedules.follow_up_batch_out_of_range|Schedules[0].Stage.GapMs schedules.gap_out_of_range"
                + "|Schedules[0].Stage.Parallel schedules.parallel_out_of_range"),
            ([followUp with { Stage = new() { BatchSize = 1, Model = "m", WalkType = DiscoveryWalkType.New } }],
                "Schedules[0].Stage.WalkType schedules.stage_setting_foreign|Schedules[0].Stage.Model schedules.stage_setting_foreign"),
            ([process with { Stage = new() { BatchSize = 2000, TitleContains = new string('t', 200) } }], null),
            ([process with { Stage = new() { BatchSize = 2001, TitleContains = new string('t', 201) } }],
                "Schedules[0].Stage.BatchSize schedules.processing_batch_out_of_range|Schedules[0].Stage.TitleContains MaximumLengthValidator"),
            ([process with { Stage = new() { BatchSize = 1, TitleContains = "a\0" } }], "Schedules[0].Stage.TitleContains StorableTextValidator"),
            ([process with { Stage = new() { BatchSize = 1, Processor = "known@1", Model = "m", PromptVersion = 1 } }], null),
            ([process with { Stage = new() { BatchSize = 1, Processor = "missing@1" } }], "Schedules[0].Stage.Processor schedules.processor_unknown"),
            ([process with { Stage = new() { BatchSize = 1, Processor = ICaptureProcessor.DefaultKey, Model = "m", PromptVersion = 1 } }],
                "Schedules[0].Stage.Model schedules.model_unused|Schedules[0].Stage.PromptVersion schedules.model_unused"),
            ([process with { Stage = new() { BatchSize = 1, Processor = "known@1", PromptVersion = 0 } }],
                "Schedules[0].Stage.PromptVersion schedules.prompt_version_not_positive"),
        ];

        foreach (var (rows, expected) in cases)
        {
            var because = string.Join(" ", rows.Select(row => row?.ToString() ?? "null"));
            Codes(Declare(new() { ContentSourceId = Guid.Empty, Schedules = rows })).Should().Equal(Expect(expected), because);
            Codes(RequestValidators.Update("known@1").Check(new() { Scope = new(), Schedules = rows })).Should().Equal(Expect(expected), because);
        }
    }

    [Fact]
    public void Steps_ShouldNameTheStepTheFieldAndTheCode_AtEachEdge()
    {
        (string Key, StepOverride Step, string? Expected)[] cases =
        [
            ("contact", new() { Lane = "olx-contact", MaxUsdPerMonth = 0 }, null),
            ("has_underscore", new(), "Steps[has_underscore] pipelines.step_key_malformed"),
            ("detail", null!, "Steps[detail] NotNullValidator"),
            ("detail", new() { Lane = "Lane One", MaxUsdPerMonth = -1 },
                "Steps[detail].Lane pipelines.step_lane_malformed|Steps[detail].MaxUsdPerMonth pipelines.step_cap_negative"),
        ];

        foreach (var (key, step, expected) in cases)
            Codes(Declare(new() { ContentSourceId = Guid.Empty, Steps = new Dictionary<string, StepOverride> { [key] = step } }))
                .Should().Equal(Expect(expected), key);
    }

    [Fact]
    public void Update_ShouldNameTheMissingMembers_WhenTheyAreNull()
    {
        Codes(RequestValidators.Update().Check(new() { Name = " ", Scope = null!, Schedules = null! })).Should()
            .Equal("Name NotEmptyValidator", "Scope NotNullValidator", "Schedules NotNullValidator");
    }

    [Fact]
    public void Failure_ShouldCarryItsSentenceAndOperands_WhenARuleIsBroken()
    {
        var error = Declare(new()
        {
            ContentSourceId = Guid.Empty, Limits = new() { MaxPages = 101 },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "99 9 * * *" }],
        })!;

        error.Message.Should().Be("The capture schedule's cron expression '99 9 * * *' cannot be read. MaxPages must be 1–100.");
        error.Failures[0].Params!["Kind"].Should().BeSameAs(WorkTypeTexts.Capture);
        error.Failures[1].Params.Should().Contain("From", 1).And.Contain("To", 100);
    }

    private static ValidationError? Declare(PipelineDeclaration declaration)
    {
        return RequestValidators.Declaration(Now, "known@1").Check(declaration);
    }

    private static IEnumerable<string> Codes(ValidationError? error)
    {
        // An argument the rule never gave stays in the sentence as its name in braces.
        (error?.Message ?? string.Empty).Replace(StepConstants.KeyPattern, string.Empty).Should().NotContain("{");
        return error is null ? [] : error.Failures.Select(failure => $"{failure.Property} {failure.Code}");
    }

    private static string[] Expect(string? expected)
    {
        return expected is null ? [] : expected.Split('|');
    }
}
