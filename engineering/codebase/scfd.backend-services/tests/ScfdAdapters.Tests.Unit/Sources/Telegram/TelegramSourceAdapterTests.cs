using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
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
    public void Serves_only_a_telegram_source_at_the_address_of_a_channel(PlatformInstanceType type, string url, bool canServe) =>
        Adapter.CanServe(ContentSource(type, url)).Should().Be(canServe);

    [Fact]
    public void Every_channel_shares_the_t_me_lane_and_waits_ten_seconds_between_requests()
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
    public void A_capture_run_never_reads_more_than_three_pages(int? saved, int resolved)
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
    public void A_pipeline_may_only_read_its_own_channels_preview_within_three_pages(string? url, string? parameter, bool restrict,
        int? maxPages, bool valid)
    {
        var scope = new PipelineScope
        {
            Url = url, IsRestrictedToPath = restrict,
            Parameters = parameter is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [parameter] = "1" },
        };

        var result = Adapter.ValidatePipeline(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"), scope, new() { MaxPages = maxPages, MaxItems = 150 });

        result.IsSuccess.Should().Be(valid);
    }

    [Fact]
    public void The_console_reads_the_channels_own_preview_as_the_saved_scope()
    {
        var model = Adapter.DescribeConfiguration(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"));

        model.ReadinessType.Should().Be(ContentSourceReadinessType.Ready);
        model.ScopeSchema.GetProperty("properties").GetProperty("url").GetProperty("const").GetString().Should().Be("https://t.me/s/demo_channel");
        model.ScopeSchema.GetProperty("limits").GetProperty("maxPages").GetProperty("maximum").GetInt32().Should().Be(3);
        model.PostView.ShouldShowSourceText.Should().BeTrue();
    }

    [Fact]
    public void The_reader_takes_precedence_for_a_telegram_source_and_serves_no_other_family()
    {
        using var provider = new ServiceCollection().AddScfdReaders().AddScfdWebBroker<TelegramSourceAdapter, TelegramPreviewCaptureReader>().BuildServiceProvider();
        var adapters = provider.GetServices<ISourceAdapter>().ToList();

        adapters.Last(adapter => adapter.CanServe(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"))).Key.Should().Be("telegram-preview");
        adapters.Where(adapter => adapter.CanServe(ContentSource(PlatformInstanceType.Telegram, "https://t.me/demo_channel"))).Should().ContainSingle();
        adapters.Where(adapter => adapter.Key == "telegram-preview" && adapter.CanServe(ContentSource(PlatformInstanceType.Other, "https://t.me/"))).Should().BeEmpty();
    }

    [Theory]
    [InlineData("https://t.me/s/demo_channel", "demo_channel")]
    [InlineData("https://t.me/s/Demo_Channel/", "demo_channel")]
    public void A_registry_seed_names_its_channel_and_its_handle(string seed, string username)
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
    public void A_seed_that_is_not_a_channels_newest_preview_names_nothing(string seed)
    {
        TelegramChannels.TryReadSeed(seed, out _).Should().BeFalse();
    }

    private static ContentSourceModel ContentSource(PlatformInstanceType type, string url) => new()
    {
        ContentPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = type, Url = new Uri(url), ReadMethod = ContentSourceReadMethod.Page,
        RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new(),
        Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
