using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Validators;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Delivery;

/// <summary>Checks the path and the code of each delivery rule at its edges.</summary>
public sealed class RequestValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly IUtcClock Clock = new UtcClock(new FakeTimeProvider(Now));
    private static readonly IDeliveryCapabilities Capabilities =
        new ModuleDeliveryCapabilities(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());

    [Fact]
    public void Declaration_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var channel = new SubscriptionDeclaration { TenantId = Guid.Empty, PipelineId = Guid.Empty };
        var selector = new SubscriptionDeclaration { TenantId = Guid.Empty, Name = "events", Selector = new() };

        (SubscriptionDeclaration Declaration, string? Expected)[] cases =
        [
            (channel, null),
            (selector, null),
            (channel with { FilterKey = "tag:fashion", Schema = "wod.event.v1", BackfillModeType = BackfillModeType.None }, null),
            (channel with { BackfillModeType = BackfillModeType.Since, BackfillSinceUtc = Now }, null),
            (channel with { Context = Pairs(DeliveryConstants.MaxContextPairs) }, null),
            (channel with
            {
                Context = new Dictionary<string, string>
                {
                    [new string('k', DeliveryConstants.MaxContextKeyLength)] = new string('v', DeliveryConstants.MaxContextValueLength), ["empty"] = "",
                },
            }, null),
            (channel with { Context = null! }, "Context subscriptions.declaration_required"),
            (channel with { Context = Pairs(DeliveryConstants.MaxContextPairs + 1) }, "Context subscriptions.context_out_of_limits"),
            (channel with { Context = With(" ", "v") }, "Context[ ] subscriptions.context_out_of_limits"),
            (channel with { Context = With(new string('k', DeliveryConstants.MaxContextKeyLength + 1), "v") },
                $"Context[{new string('k', DeliveryConstants.MaxContextKeyLength + 1)}] subscriptions.context_out_of_limits"),
            (channel with { Context = With("k", null!) }, "Context[k] subscriptions.context_out_of_limits"),
            (channel with { Context = With("k", new string('v', DeliveryConstants.MaxContextValueLength + 1)) }, "Context[k] subscriptions.context_out_of_limits"),
            (channel with { Context = With("k", "a\0") }, "Context[k] StorableTextValidator"),
            (channel with { PipelineId = null }, "PipelineId subscriptions.pipeline_required"),
            (channel with { Name = "events" }, "Name subscriptions.name_without_selector"),
            (selector with { PipelineId = Guid.Empty }, "PipelineId subscriptions.selector_with_pipeline"),
            (selector with { FilterKey = "tag:fashion" }, "FilterKey subscriptions.selector_with_filter"),
            (selector with { Name = null }, "Name subscriptions.name_malformed"),
            (selector with { Name = "Events" }, "Name subscriptions.name_malformed"),
            (channel with { BackfillModeType = (BackfillModeType)99 }, "BackfillModeType subscriptions.backfill_bound_mismatch"),
            (channel with { BackfillModeType = BackfillModeType.Since }, "BackfillSinceUtc subscriptions.backfill_bound_mismatch"),
            (channel with { BackfillSinceUtc = Now }, "BackfillSinceUtc subscriptions.backfill_bound_mismatch"),
            (channel with { BackfillModeType = BackfillModeType.Since, BackfillSinceUtc = Now.AddTicks(10) },
                "BackfillSinceUtc subscriptions.backfill_in_future"),
            (channel with { Schema = "wod.post.v2" }, "Schema subscriptions.schema_unknown"),
            (channel with { FilterKey = "nobody" }, "FilterKey subscriptions.filter_unknown"),
            (channel with { FilterKey = "tag:" + new string('t', DeliveryConstants.MaxFilterKeyLength) }, "FilterKey subscriptions.filter_unknown"),
            (channel with { FilterKey = "tag:x\0" }, "FilterKey StorableTextValidator"),
            (selector with { Selector = new() { Domains = [new() { Key = "a b" }] } }, "Selector.Domains[0].Key selectors.domain_key_malformed"),
            (channel with { PipelineId = null, Schema = "x", Context = With("k", null!) },
                "Context[k] subscriptions.context_out_of_limits|PipelineId subscriptions.pipeline_required|Schema subscriptions.schema_unknown"),
        ];

        var validator = Adapt(new SubscriptionDeclarationValidator(Clock, Capabilities));
        foreach (var (declaration, expected) in cases)
            Codes(validator.Check(declaration)).Should().Equal(Expect(expected), declaration.ToString());
    }

    [Fact]
    public void Selector_ShouldPointAtWhatWasSent()
    {
        var selector = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event, (SubjectType)99],
            Domains =
            [
                null!,
                new() { Key = "Sports" },
                new() { Key = "sports", Except = ["not read: the stored form drops this entry"] },
                new() { Key = "style", Except = ["style/a", "style/a_b", "sports/running"] },
            ],
            Topics = ["runway", "a b"],
            ExcludeDomains = ["a//b"],
            ExcludeTopics = ["-a"],
            ContentSources = new()
            {
                Include =
                [
                    new(),
                    new() { PipelineId = Guid.Empty, Context = With(" ", "v") },
                    new() { PipelineId = Guid.NewGuid(), Context = With("k", "a\0") },
                ],
                Exclude = [new() { PipelineId = Guid.Empty, Context = With("k", "v") }],
            },
        };

        Codes(SelectorValidation.Check(selector)).Should().Equal(
            "SubjectTypes[1] selectors.subject_type_unknown",
            "Domains[3].Except[1] selectors.exception_malformed",
            "Domains[3].Except[2] selectors.exception_outside_domain",
            "Topics[1] selectors.topic_malformed",
            "ExcludeDomains[0] selectors.excluded_domain_malformed",
            "ExcludeTopics[0] selectors.topic_malformed",
            "ContentSources.Include[0] selectors.ref_target_count",
            "ContentSources.Include[1].Context[ ] selectors.context_key_length",
            "ContentSources.Include[2].Context[k] StorableTextValidator",
            "ContentSources.Exclude[0].Context selectors.excluded_ref_context");
    }

    [Fact]
    public void SelectorUpdate_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var valid = new SelectorUpdate { Selector = new() };

        (SelectorUpdate Update, string? Expected)[] cases =
        [
            (valid, null),
            (valid with { UpdatedBy = new string('u', DeliveryConstants.MaxUpdatedByLength), WindowSinceUtc = Now }, null),
            (valid with { WindowSinceUtc = Now.AddDays(-SelectorRules.MaxWindowDays) }, null),
            (valid with { Selector = null! }, "Selector subscriptions.selector_required"),
            (valid with { UpdatedBy = new string('u', DeliveryConstants.MaxUpdatedByLength + 1) }, "UpdatedBy subscriptions.updated_by_too_long"),
            (valid with { UpdatedBy = "a\0" }, "UpdatedBy StorableTextValidator"),
            (valid with { WindowSinceUtc = Now.AddTicks(10) }, "WindowSinceUtc subscriptions.window_in_future"),
            (valid with { WindowSinceUtc = Now.AddDays(-SelectorRules.MaxWindowDays).AddTicks(-10) }, "WindowSinceUtc subscriptions.window_too_old"),
            (valid with { Selector = new() { Topics = ["a b"] } }, "Selector.Topics[0] selectors.topic_malformed"),
        ];

        var validator = Adapt(new SelectorUpdateValidator(Clock));
        foreach (var (update, expected) in cases)
            Codes(validator.Check(update)).Should().Equal(Expect(expected), update.ToString());
    }

    [Fact]
    public void Preview_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var valid = new SubscriptionPreviewRequest { TenantId = Guid.Empty, Selector = new() };

        (SubscriptionPreviewRequest Request, string? Expected)[] cases =
        [
            (valid, null),
            (valid with { Samples = 0, Schema = "wod.post.v1", SinceUtc = Now }, null),
            (valid with { Samples = DeliveryConstants.MaxPreviewSamples, SinceUtc = Now.AddDays(-SelectorRules.MaxWindowDays) }, null),
            (valid with { Selector = null! }, "Selector subscriptions.preview_selector_required"),
            (valid with { Samples = -1 }, "Samples subscriptions.samples_out_of_range"),
            (valid with { Samples = DeliveryConstants.MaxPreviewSamples + 1 }, "Samples subscriptions.samples_out_of_range"),
            (valid with { Schema = "" }, "Schema subscriptions.schema_unknown"),
            (valid with { SinceUtc = Now.AddTicks(10) }, "SinceUtc subscriptions.preview_window_in_future"),
            (valid with { SinceUtc = Now.AddDays(-SelectorRules.MaxWindowDays).AddTicks(-10) }, "SinceUtc subscriptions.preview_window_too_old"),
        ];

        var validator = Adapt(new SubscriptionPreviewRequestValidator(Clock));
        foreach (var (request, expected) in cases)
            Codes(validator.Check(request)).Should().Equal(Expect(expected), request.ToString());
    }

    [Fact]
    public void StateAndPage_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var state = Adapt(new SubscriptionStateUpdateValidator());
        foreach (var status in Enum.GetValues<SubscriptionStatus>())
            Codes(state.Check(new() { Status = status })).Should().BeEmpty(status.ToString());
        Codes(state.Check(new() { Status = (SubscriptionStatus)99 })).Should().Equal("Status subscriptions.state_unknown");

        var page = Adapt(new DeliveryEventPageValidator());
        Codes(page.Check(new(1))).Should().BeEmpty();
        Codes(page.Check(new(DeliveryConstants.MaxPullLimit))).Should().BeEmpty();
        Codes(page.Check(new(0))).Should().Equal("Limit request.limit_out_of_range");
        Codes(page.Check(new(DeliveryConstants.MaxPullLimit + 1))).Should().Equal("Limit request.limit_out_of_range");
    }

    [Fact]
    public void DiffAndAdoption_ShouldNameTheFieldAndTheCode_AtEachEdge()
    {
        var diff = Adapt(new SelectorDiffRequestValidator(Clock, Capabilities));
        var valid = new SelectorDiffRequest { SubscriptionId = Guid.Empty, FilterKey = "tag:fashion" };
        (SelectorDiffRequest Request, string? Expected)[] cases =
        [
            (valid, null),
            (valid with { Limit = 1, SinceUtc = Now }, null),
            (valid with { Limit = 1000, SinceUtc = Now.AddDays(-SelectorRules.MaxWindowDays) }, null),
            (valid with { FilterKey = "nobody" }, "FilterKey subscriptions.filter_unknown"),
            (valid with { Limit = 0 }, "Limit request.limit_out_of_range"),
            (valid with { Limit = 1001 }, "Limit request.limit_out_of_range"),
            (valid with { SinceUtc = Now.AddTicks(10) }, "SinceUtc subscriptions.diff_window_in_future"),
            (valid with { SinceUtc = Now.AddDays(-SelectorRules.MaxWindowDays).AddTicks(-10) }, "SinceUtc subscriptions.diff_window_too_old"),
        ];
        foreach (var (request, expected) in cases)
            Codes(diff.Check(request)).Should().Equal(Expect(expected), request.ToString());

        var adopt = Adapt(new SelectorAdoptRequestValidator());
        var into = Guid.NewGuid();
        Codes(adopt.Check(new() { IntoSubscriptionId = into, FromSubscriptionIds = [Guid.NewGuid()] })).Should().BeEmpty();
        Codes(adopt.Check(new() { IntoSubscriptionId = into, FromSubscriptionIds = null! })).Should()
            .Equal("FromSubscriptionIds subscriptions.adoption_sources_required");
        Codes(adopt.Check(new() { IntoSubscriptionId = into, FromSubscriptionIds = [] })).Should()
            .Equal("FromSubscriptionIds subscriptions.adoption_sources_empty");
        Codes(adopt.Check(new() { IntoSubscriptionId = into, FromSubscriptionIds = [into] })).Should()
            .Equal("FromSubscriptionIds subscriptions.adoption_of_itself");
    }

    private static Dictionary<string, string> Pairs(int count)
    {
        return Enumerable.Range(0, count).ToDictionary(index => "key" + index, index => "value" + index);
    }

    private static Dictionary<string, string> With(string key, string value)
    {
        return new() { [key] = value };
    }

    private static WoD.Sdk.Beta.Be.Foundation.Validation.IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }

    private static IEnumerable<string> Codes(ValidationError? error)
    {
        // An argument the rule never gave stays in the sentence as its name in braces.
        (error?.Message ?? string.Empty).Should().NotContain("{");
        return error is null ? [] : error.Failures.Select(failure => $"{failure.Property} {failure.Code}");
    }

    private static string[] Expect(string? expected)
    {
        return expected is null ? [] : expected.Split('|');
    }
}
