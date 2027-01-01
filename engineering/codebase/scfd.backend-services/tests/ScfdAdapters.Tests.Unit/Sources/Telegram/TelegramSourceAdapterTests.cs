using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Sources.Telegram;

public sealed class TelegramSourceAdapterTests
{
    private static readonly TelegramSourceAdapter Adapter = new();

    [Theory]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/demo_channel", true)]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/Demo_Channel", true)]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/abc", false)]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/", false)]
    [InlineData(PlatformInstanceType.Telegram, "https://example.test/demo_channel", false)]
    [InlineData(PlatformInstanceType.Other, "https://t.me/demo_channel", false)]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/demo_channel/", false)]
    public void CanServe_ShouldReturnTrueOnlyForATelegramSourceAtAChannelAddress(
        PlatformInstanceType type,
        string url,
        bool canServe)
    {
        Adapter.CanServe(ContentSource(type, url)).Should().Be(canServe);
    }

    [Fact]
    public void Describe_ShouldShareTheTMeLaneAndWaitTenSeconds_WhenChannelsDiffer()
    {
        var first = Adapter.Describe(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"));
        var second = Adapter.Describe(ContentSource(PlatformInstanceType.Telegram, "https://t.me/other_channel"));

        first.SourceUrl.Should().Be("https://t.me/s/demo_channel");
        second.SourceUrl.Should().Be("https://t.me/s/other_channel");
        first.HostKey.Should().Be("t.me").And.Be(second.HostKey);
        var step = first.Steps.Should().ContainSingle().Subject;
        (step.Key, step.RoleType, step.Requires.MinDelay).Should().Be(("enumerate", StepRoleType.Enumerate, (TimeSpan?)TimeSpan.FromSeconds(10)));
        first.Plans[WorkType.Capture].Should().Equal("enumerate");
        first.Plans[WorkType.Sweep].Should().Equal("enumerate");
        first.Plans.Should().NotContainKey(WorkType.Check, "a preview offers no deletion check");
        Adapter.Key.Should().Be("telegram-preview");
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(25, 3)]
    public void ResolveRunLimits_ShouldCapAtThreePages_WhenRunIsCaptureOrSweep(int? saved, int resolved)
    {
        var source = ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel");
        var limits = new PipelineLimits { MaxPages = saved, MaxItems = 150 };

        Adapter.ResolveRunLimits(source, limits, WorkType.Capture).Should().Be(limits with { MaxPages = resolved });
        Adapter.ResolveRunLimits(source, limits, WorkType.Sweep).MaxPages.Should().Be(resolved);
        Adapter.ResolveRunLimits(source, limits, WorkType.Check).Should().Be(limits);
    }

    [Theory]
    [InlineData("https://t.me/s/demo_channel", null, false, 3, true)]
    [InlineData(null, null, false, 3, true)]
    [InlineData("https://t.me/s/Demo_Channel/", null, false, null, true)]
    [InlineData("https://t.me/s/other_channel", null, false, 3, false)]
    [InlineData("https://t.me/demo_channel", null, false, 3, false)]
    [InlineData("https://t.me/s/demo_channel?before=5", null, false, 3, false)]
    [InlineData("https://t.me/s/demo_channel", "before", false, 3, false)]
    [InlineData("https://t.me/s/demo_channel", null, true, 3, false)]
    [InlineData("https://t.me/s/demo_channel", null, false, 4, false)]
    [InlineData("https://t.me/s/demo_channel", null, false, 0, false)]
    public void ValidatePipeline_ShouldAllowOnlyTheOwnChannelPreviewWithinThreePages(
        string? url,
        string? parameter,
        bool restrict,
        int? maxPages,
        bool valid)
    {
        var scope = new PipelineScope
        {
            Url = url, IsRestrictedToPath = restrict,
            Parameters = parameter is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [parameter] = "1" },
        };

        var result = Adapter.ValidatePipeline(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"), scope, new() { MaxPages = maxPages, MaxItems = 150 });

        result.IsSuccess.Should().Be(valid);
    }

    [Theory]
    [InlineData(null, "q", false, 3, 150, "Scope.Parameters")]
    [InlineData(null, null, true, 3, 150, "Scope.IsRestrictedToPath")]
    [InlineData("https://t.me/s/another_channel", null, false, 3, 150, "Scope.Url")]
    [InlineData(null, null, false, 4, 150, "Limits.MaxPages")]
    [InlineData(null, null, false, 3, 0, "Limits.MaxItems")]
    public void ValidatePipeline_ShouldNameTheFieldItRefuses(
        string? url,
        string? parameter,
        bool restrict,
        int maxPages,
        int maxItems,
        string field)
    {
        var scope = new PipelineScope
        {
            Url = url, IsRestrictedToPath = restrict,
            Parameters = parameter is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [parameter] = "1" },
        };

        var result = Adapter.ValidatePipeline(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"), scope,
            new() { MaxPages = maxPages, MaxItems = maxItems });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(field);
    }

    [Fact]
    public void DescribeConfiguration_ShouldOfferTheOwnChannelPreviewAsTheSavedScope()
    {
        var model = Adapter.DescribeConfiguration(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"));

        model.ReadinessType.Should().Be(ContentSourceReadinessType.Ready);
        model.ScopeSchema.GetProperty("properties").GetProperty("url").GetProperty("const").GetString().Should().Be("https://t.me/s/demo_channel");
        model.ScopeSchema.GetProperty("limits").GetProperty("maxPages").GetProperty("maximum").GetInt32().Should().Be(3);
        model.PostView.ShouldShowSourceText.Should().BeTrue();
    }

    [Fact]
    public void Of_ShouldServeOnlyATelegramSource_WhenTheSharedReaderIsBound()
    {
        using var provider = new ServiceCollection().AddScfdReaders()
            .AddScfdWebBroker<TelegramSourceAdapter, TelegramPreviewCaptureReader>(ContentSourceReadMethod.Page).BuildServiceProvider();
        var readers = new SourceReaders(provider.GetServices<SourceReaderBinding>());

        readers.Of(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"))!.Key.Should().Be("telegram-preview");
        provider.GetServices<ISourceAdapter>()
            .Where(adapter => adapter.CanServe(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"))).Should().ContainSingle();
        readers.Of(ContentSource(PlatformInstanceType.Other, "https://t.me/")).Should().BeNull();
    }

    [Theory]
    [InlineData("https://t.me/s/demo_channel", "demo_channel")]
    [InlineData("https://t.me/s/Demo_Channel/", "demo_channel")]
    public void TryReadSeed_ShouldNameTheChannelAndHandle_WhenSeedIsARegistrySeed(string seed, string username)
    {
        TelegramChannels.TryReadSeed(seed, out string read).Should().BeTrue();
        read.Should().Be(username);
        TelegramChannels.TryReadSource(new Uri("https://t.me/" + username), out string source).Should().BeTrue();
        source.Should().Be(username);
    }

    [Theory]
    [InlineData("https://t.me/demo_channel")]
    [InlineData("https://t.me/s/demo_channel?before=5")]
    [InlineData("https://example.test/s/demo_channel")]
    [InlineData("not a url")]
    public void TryReadSeed_ShouldReturnFalse_WhenSeedIsNotANewestPreview(string seed)
    {
        TelegramChannels.TryReadSeed(seed, out _).Should().BeFalse();
    }

    private static ContentSourceModel ContentSource(PlatformInstanceType type, string url)
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = type, Url = new Uri(url), ReadMethod = ContentSourceReadMethod.Page,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }
}
