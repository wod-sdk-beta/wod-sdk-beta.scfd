using AwesomeAssertions;
using Scfd.Tests.Unit.ContentPackages;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace Scfd.Tests.Unit.Registration;

/// <summary>The rules every registered pipeline plan passes before a sync reads it.</summary>
public sealed class PipelinePlanRulesTests
{
    private const string Host = "https://market.example/";

    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    private static readonly ContentPackageDeclaration[] Packages =
    [
        SyncSamples.Package([SyncSamples.Publisher("market")], [SyncSamples.Source("market_site", "market", Host)],
            [ContentSourceCategoryBinding.Of<SyncCategoryType>(new ContentSourceKey("market_site"), "market_categories")]),
        SyncSamples.Package([SyncSamples.Publisher("poster")], [SyncSamples.Source("poster_site", "poster", "https://poster.example/")]),
    ];

    private static readonly PipelineOperationSpec Capture = new()
    {
        Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2),
    };

    private static readonly PipelineOperationSpec Check = new() { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 3 * * *" };

    private static readonly PipelineTargetSpec Stalls = new()
    {
        Key = "stalls", Name = "Market · Stalls", Url = Host + "stalls",
        Selection = new() { ExternalCategoryKey = "stalls", Region = "tashkent" },
        Limits = new() { MaxItems = 60 }, Operations = [Capture, Check],
    };

    private static readonly PipelineTargetSpec Fruit = Stalls with
    {
        Key = "fruit", Name = "Market · Fruit", Url = Host + "fruit", Selection = new() { ExternalCategoryKey = "fruit" },
    };

    private static readonly PipelinePlanDeclaration Market = Plan("market_site", Stalls, Fruit);

    private static readonly PipelinePlanDeclaration Poster = Plan("poster_site",
        Stalls with { Url = "https://poster.example/ru/stalls", Selection = new() { Section = "stalls", Locale = "ru" } });

    [Fact]
    public void Validate_ShouldAcceptThePlans_WhateverOrderTheyAreRegisteredIn()
    {
        PipelinePlanRules.Validate([], Packages, Now).Should().BeNull();
        PipelinePlanRules.Validate([Market, Poster], Packages, Now).Should().BeNull();
        PipelinePlanRules.Validate([Poster, Market], Packages, Now).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldCountOnePlanOnce_WhenTheSameInstanceIsRegisteredTwice()
    {
        PipelinePlanRules.Validate([Market, Poster, Market], Packages, Now).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectBothPlans_WhenTwoPlansNameOneSource(bool reversed)
    {
        var other = Plan("market_site", Stalls with { Limits = new() { MaxItems = 500 } });

        var field = Fields(reversed ? [other, Market] : [Market, other]).Should().ContainSingle().Which;

        field.Code.Should().Be("DuplicatePlan");
        field.Property.Should().Be("ContentSourceKey");
        field.Message.Should().Contain("2 pipeline plans").And.Contain("market_site");
    }

    [Fact]
    public void Validate_ShouldRejectThePlan_WhenNoLoadedPackageDeclaresItsSource()
    {
        var field = Fields([Plan("ghost_site", Stalls)]).Should().ContainSingle().Which;

        field.Code.Should().Be("ForeignSource");
        field.Message.Should().Contain("ghost_site");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Stalls")]
    [InlineData("fresh-stalls")]
    [InlineData("_stalls")]
    [InlineData("stalls\n")]
    public void Validate_ShouldRejectTheTarget_WhenItsKeyIsNoSnakeCase(string key)
    {
        Codes(Stalls with { Key = key }).Should().Equal("InvalidTargetKey");
    }

    [Fact]
    public void Validate_ShouldBoundTheTargetKeyAt64Characters()
    {
        Codes(Stalls with { Key = "fresh_" + new string('a', 58) }).Should().BeEmpty();
        Codes(Stalls with { Key = new string('a', 65) }).Should().Equal("InvalidTargetKey");
    }

    [Fact]
    public void Validate_ShouldRejectTheTargets_WhenAKeyRepeats()
    {
        var field = Fields([Plan("market_site", Stalls, Fruit with { Key = "stalls" })]).Should().ContainSingle().Which;

        field.Code.Should().Be("DuplicateTargetKey");
        field.Message.Should().Contain("stalls").And.Contain("market_site");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validate_ShouldRejectTheTarget_WhenItsNameIsBlank(string name)
    {
        Codes(Stalls with { Name = name }).Should().Equal("InvalidName");
    }

    [Fact]
    public void Validate_ShouldRejectTheTarget_WhenItsSelectionStatesNothing()
    {
        Codes(Stalls with { Selection = new() }).Should().Equal("MissingSelection");
        Codes(Stalls with { Selection = new() { Region = " " } }).Should().Equal("MissingSelection");
    }

    [Fact]
    public void Validate_ShouldRejectTheTargets_WhenTwoSelectTheSame()
    {
        var field = Fields([Plan("market_site", Stalls, Fruit with { Selection = Stalls.Selection with { } })]).Should().ContainSingle().Which;

        field.Code.Should().Be("DuplicateSelection");
        field.Message.Should().Contain("stalls, fruit");
    }

    [Theory]
    [InlineData("vegetables")]
    [InlineData("Stalls")]
    [InlineData("0")]
    public void Validate_ShouldRejectTheTarget_WhenItsCategoryIsNoMemberOfTheBoundEnum(string category)
    {
        Codes(Stalls with { Selection = new() { ExternalCategoryKey = category } }).Should().Equal("UnknownCategory");
    }

    [Fact]
    public void Validate_ShouldRejectACategory_WhenThePackageBindsNoEnumToTheSource()
    {
        var target = Poster.Targets[0] with { Selection = new() { ExternalCategoryKey = "stalls" } };

        var field = Fields([Plan("poster_site", target)]).Should().ContainSingle().Which;

        field.Code.Should().Be("UnknownCategory");
        field.Message.Should().Contain("binds no category enum");
    }

    [Theory]
    [InlineData("/stalls")]
    [InlineData("http://market.example/stalls")]
    [InlineData("https://market.example:8443/stalls")]
    [InlineData("https://user@market.example/stalls")]
    [InlineData("https://poster.example/stalls")]
    public void Validate_ShouldRejectTheTarget_WhenItsUrlIsNoHttpsUrlOnTheSourcesHost(string url)
    {
        var field = Fields([Plan("market_site", Stalls with { Url = url })]).Should().ContainSingle().Which;

        field.Code.Should().Be("ForeignUrl");
        field.Message.Should().Contain("market.example");
    }

    [Fact]
    public void Validate_ShouldRejectTheTarget_WhenItsUrlIsTooLongToStore()
    {
        Codes(Stalls with { Url = Host + new string('a', PipelineConstants.MaxScopeKeyLength) }).Should().Equal("InvalidUrl");
    }

    [Fact]
    public void Validate_ShouldRejectTheTargets_WhenTheirUrlsAreOneRoute()
    {
        var field = Fields([Plan("market_site", Stalls with { Url = Host + "all?b=2&a=1" }, Fruit with { Url = Host + "all?a=1&b=2" })])
            .Should().ContainSingle().Which;

        field.Code.Should().Be("DuplicateUrl");
        field.Message.Should().Contain("stalls, fruit");
    }

    [Fact]
    public void Validate_ShouldRejectTheTarget_WhenALimitIsOutsideItsBounds()
    {
        Codes(Stalls with { Limits = new() { MaxItems = PipelineConstants.MaxItemsCap + 1 } }).Should().Equal("InvalidLimits");
        Codes(Stalls with { Limits = new() { MaxRequests = 0 } }).Should().Equal("InvalidLimits");
    }

    [Fact]
    public void Validate_ShouldRejectTheTarget_WhenItDeclaresNoOperation()
    {
        Codes(Stalls with { Operations = [] }).Should().Equal("MissingOperation");
    }

    [Theory]
    [InlineData(WorkType.Metrics)]
    [InlineData(WorkType.PostContentProcessing)]
    [InlineData(WorkType.Sweep)]
    [InlineData(WorkType.Link)]
    public void Validate_ShouldRejectTheOperation_WhenItsKindDoesNotCollect(WorkType kind)
    {
        Codes(Stalls with { Operations = [Capture, Check with { Type = kind }] }).Should().Equal("ForeignOperation");
    }

    [Fact]
    public void Validate_ShouldRejectTheOperations_WhenAKindRepeats()
    {
        Codes(Stalls with { Operations = [Capture, Capture with { Every = TimeSpan.FromHours(6) }] }).Should().Equal("InvalidCadence");
    }

    public static TheoryData<PipelineOperationSpec> BrokenCadences =>
    [
        Capture with { Every = PipelineConstants.MinInterval - TimeSpan.FromSeconds(1) },
        Capture with { Every = null },
        Capture with { Cron = "0 3 * * *" },
        Capture with { ModeType = ScheduleModeType.Adaptive },
        Check with { Cron = "0 25 * * *" },
        Check with { TimeZone = "Asia/Atlantis" },
    ];

    [Theory]
    [MemberData(nameof(BrokenCadences))]
    public void Validate_ShouldRejectTheOperation_WhenItsCadenceCannotRun(PipelineOperationSpec operation)
    {
        Codes(Stalls with { Operations = [operation] }).Should().Equal("InvalidCadence");
    }

    [Fact]
    public void Validate_ShouldRejectCaptureBesideTheStages_AsWhenAnOperatorTurnsBothOn()
    {
        Codes(Stalls with { Operations = [Capture, Capture with { Type = WorkType.PostPreviewCapture }] }).Should().Equal("InvalidCadence");
    }

    [Fact]
    public void Validate_ShouldListEveryProblem_WhenSeveralRulesBreak()
    {
        var broken = Stalls with { Key = "Stalls", Name = "", Limits = new() { MaxPages = 0 }, Operations = [] };

        Fields([Plan("market_site", broken), Plan("ghost_site", Fruit with { Selection = new() })]).Select(field => field.Code).Should().Equal(
            "InvalidTargetKey", "InvalidName", "InvalidLimits", "MissingOperation", "ForeignSource", "MissingSelection");
    }

    [Fact]
    public void Normalize_ShouldGiveEqualJson_WhateverOrderThePlansTargetsAndOperationsAreDeclaredIn()
    {
        var shuffled = Plan("market_site", Fruit with { Operations = [Check, Capture] }, Stalls with { Operations = [Check, Capture] });

        var ordered = PipelinePlanRules.Normalize([Market, Poster]);

        ordered.Select(plan => plan.ContentSourceKey.Value).Should().Equal("market_site", "poster_site");
        ordered[0].Targets.Select(target => target.Key).Should().Equal("fruit", "stalls");
        ordered[0].Targets[0].Operations.Select(operation => operation.Type).Should().Equal(WorkType.Capture, WorkType.Check);
        StoreJson.Write(PipelinePlanRules.Normalize([Poster, shuffled])).Should().Be(StoreJson.Write(ordered));
    }

    [Fact]
    public void Normalize_ShouldKeepOnePlan_WhenTheSameInstanceIsRegisteredTwice()
    {
        PipelinePlanRules.Normalize([Market, Market]).Should().ContainSingle();
    }

    private static PipelinePlanDeclaration Plan(string source, params PipelineTargetSpec[] targets)
    {
        return new() { ContentSourceKey = new ContentSourceKey(source), Targets = targets };
    }

    private static IEnumerable<string> Codes(PipelineTargetSpec target)
    {
        return PipelinePlanRules.Validate([Plan("market_site", target)], Packages, Now)?.Failures.Select(field => field.Code) ?? [];
    }

    private static IReadOnlyList<FieldError> Fields(IReadOnlyList<PipelinePlanDeclaration> plans)
    {
        var error = PipelinePlanRules.Validate(plans, Packages, Now);
        error.Should().NotBeNull();

        return error!.Failures;
    }
}
