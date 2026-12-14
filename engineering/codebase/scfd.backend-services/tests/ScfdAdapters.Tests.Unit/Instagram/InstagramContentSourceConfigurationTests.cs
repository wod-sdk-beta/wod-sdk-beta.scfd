using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Instagram;

public sealed class InstagramContentSourceConfigurationTests
{
    [Theory]
    [InlineData("instagram.com")]
    [InlineData("www.instagram.com")]
    public void Connection_readiness_is_independent_of_publishers_and_does_not_expose_credentials(string host)
    {
        InstagramOptions settings = InstagramClientTests.Settings();
        var adapter = new InstagramSourceAdapter(Options.Create(settings));

        var configuration = adapter.DescribeConfiguration(ContentSource(host));

        configuration.ReadinessType.Should().Be(ContentSourceReadinessType.Ready);
        adapter.Describe(ContentSource(host)).Plans.Keys.Should().BeEquivalentTo(new[] { WorkType.Capture, WorkType.Sweep });
        ((object)adapter).Should().NotBeAssignableTo<IContentSourceSectionCatalog>();
        JsonSerializer.Serialize(configuration).Should().NotContain(settings.AccessToken).And.NotContain(settings.ProfessionalAccountId);
        adapter.ValidatePipeline(ContentSource(host), new() { Url = $"https://{host}/new.publisher/" },
            new() { PageSize = 7, MaxPages = 3 }).IsSuccess.Should().BeTrue();
        adapter.ValidatePipeline(ContentSource(host), new() { Url = $"https://{host}/another_publisher/" },
            new() { PageSize = 50, MaxPages = 100 }).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Collection_metadata_exposes_only_posts_and_preserves_legacy_effective_bounds()
    {
        var adapter = new InstagramSourceAdapter();
        var limits = adapter.DescribeConfiguration(ContentSource()).ScopeSchema.GetProperty("limits");
        limits.EnumerateObject().Select(property => property.Name).Should().Equal("maxItems");
        limits.GetProperty("maxItems").GetProperty("title").GetString().Should().Be("Posts per run");
        adapter.ResolveRunLimits(ContentSource(), new(), WorkType.Capture).MaxItems.Should().Be(100);
        adapter.ResolveRunLimits(ContentSource(), new() { PageSize = 1, MaxPages = 1 }, WorkType.Capture).MaxItems.Should().Be(1);
        var resolved = adapter.ResolveRunLimits(ContentSource(), new() { MaxItems = 150, PageSize = 1, MaxPages = 1 }, WorkType.Capture);
        resolved.MaxItems.Should().Be(150);
        resolved.PageSize.Should().Be(50);
        resolved.MaxPages.Should().Be(100);
        var processing = new PipelineLimits { MaxItems = 7 };
        adapter.ResolveRunLimits(ContentSource(), processing, WorkType.PostContentProcessing).Should().Be(processing);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2001)]
    public void Invalid_post_limits_are_rejected(int maximum)
    {
        new InstagramSourceAdapter().ValidatePipeline(ContentSource(), new() { Url = "https://www.instagram.com/publisher/" },
            new() { MaxItems = maximum }).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void Missing_connection_does_not_prevent_saving_a_valid_profile_pipeline()
    {
        var adapter = new InstagramSourceAdapter();

        adapter.DescribeConfiguration(ContentSource()).ReadinessType.Should().Be(ContentSourceReadinessType.ConfigurationRequired);
        adapter.ValidatePipeline(ContentSource(), new() { Url = "https://www.instagram.com/publisher/" }, new())
            .IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("teplofest")]
    [InlineData("teplostore_2022")]
    public void Publisher_sources_expose_one_bound_profile_and_share_the_provider_host(string username)
    {
        var adapter = new InstagramSourceAdapter();
        var source = ContentSource(username);
        string profile = $"https://www.instagram.com/{username}/";

        adapter.CanServe(source).Should().BeTrue();
        adapter.Describe(source).SourceUrl.Should().Be(profile);
        adapter.Describe(source).HostKey.Should().Be("www.instagram.com");
        adapter.DescribeConfiguration(source).ScopeSchema.GetProperty("properties").GetProperty("url").GetProperty("const")
            .GetString().Should().Be(profile);
        adapter.ValidatePipeline(source, new() { Url = profile }, new()).IsSuccess.Should().BeTrue();
        adapter.ValidatePipeline(source, new() { Url = "https://www.instagram.com/other.publisher/" }, new())
            .IsSuccess.Should().BeFalse();
        adapter.ValidatePipeline(source, new() { Url = $"https://instagram.com/{username}/" }, new())
            .IsSuccess.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://www.instagram.com/")]
    [InlineData("http://www.instagram.com/publisher/")]
    [InlineData("https://instagram.com/publisher/")]
    [InlineData("https://www.instagram.com:8443/publisher/")]
    [InlineData("https://user:secret@www.instagram.com/publisher/")]
    [InlineData("https://www.instagram.com/p/ABC/")]
    [InlineData("https://www.instagram.com/reels/")]
    [InlineData("https://www.instagram.com/direct/")]
    [InlineData("https://www.instagram.com/accounts/")]
    [InlineData("https://www.instagram.com/publisher/?access_token=synthetic")]
    [InlineData("https://www.instagram.com/publisher/#fragment")]
    [InlineData("https://www.instagram.com.example/publisher/")]
    public void Invalid_profile_scopes_are_rejected_before_a_pipeline_can_be_saved(string? url)
    {
        new InstagramSourceAdapter().ValidatePipeline(ContentSource(), new() { Url = url }, new()).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void Profile_pipeline_rejects_path_restriction_and_arbitrary_parameters()
    {
        var adapter = new InstagramSourceAdapter();
        var profile = new PipelineScope { Url = "https://www.instagram.com/publisher/" };

        adapter.ValidatePipeline(ContentSource(), profile with { IsRestrictedToPath = true }, new()).IsSuccess.Should().BeFalse();
        adapter.ValidatePipeline(ContentSource(), profile with { Parameters = new Dictionary<string, string> { ["username"] = "other" } }, new())
            .IsSuccess.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(51, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Provider_page_and_run_limits_are_validated_on_the_saved_pipeline(int pageSize, int maxPages)
    {
        new InstagramSourceAdapter().ValidatePipeline(ContentSource(), new() { Url = "https://www.instagram.com/publisher/" },
            new() { PageSize = pageSize, MaxPages = maxPages }).IsSuccess.Should().BeFalse();
    }

    [Theory]
    [InlineData("bad/handle")]
    [InlineData("publisher with whitespace")]
    [InlineData("https://www.instagram.com/publisher/")]
    [InlineData("@publisher")]
    [InlineData("accounts")]
    public void Invalid_publisher_source_handles_are_not_served(string handle)
    {
        var adapter = new InstagramSourceAdapter();
        adapter.CanServe(ContentSource(handle)).Should().BeFalse();
        adapter.CanServe(ContentSource() with { PlatformInstanceType = PlatformInstanceType.Other }).Should().BeFalse();
    }

    private static ContentSourceModel ContentSource(string handle = "www.instagram.com") => new()
    {
        ContentPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri($"https://www.instagram.com/{handle}/"), ReadMethod = ContentSourceReadMethod.Api,
        IsAiAllowed = false, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new(),
        Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
