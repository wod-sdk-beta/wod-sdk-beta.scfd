using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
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
    public void DescribeConfiguration_ShouldBeReadyForAnyPublisherWithoutExposingCredentials(string host)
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
    public void DescribeConfiguration_ShouldExposeOnlyPostsAndKeepLegacyEffectiveBounds()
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
    [InlineData("https://www.instagram.com/another/path/", 50, 100, 2000, "Scope.Url")]
    [InlineData("https://www.instagram.com/publisher/", 51, 100, 2000, "Limits.PageSize")]
    [InlineData("https://www.instagram.com/publisher/", 50, 101, 2000, "Limits.MaxPages")]
    [InlineData("https://www.instagram.com/publisher/", 50, 100, 2001, "Limits.MaxItems")]
    public void ValidatePipeline_ShouldNameTheFieldItRefuses(
        string url,
        int pageSize,
        int maxPages,
        int maxItems,
        string field)
    {
        var result = new InstagramSourceAdapter().ValidatePipeline(ContentSource(), new() { Url = url },
            new() { PageSize = pageSize, MaxPages = maxPages, MaxItems = maxItems });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(field);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2001)]
    public void ValidatePipeline_ShouldFail_WhenPostLimitIsOutOfRange(int maximum)
    {
        new InstagramSourceAdapter().ValidatePipeline(ContentSource(), new() { Url = "https://www.instagram.com/publisher/" },
            new() { MaxItems = maximum }).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ValidatePipeline_ShouldSucceed_WhenConnectionIsMissingButProfileIsValid()
    {
        var adapter = new InstagramSourceAdapter();

        adapter.DescribeConfiguration(ContentSource()).ReadinessType.Should().Be(ContentSourceReadinessType.ConfigurationRequired);
        adapter.ValidatePipeline(ContentSource(), new() { Url = "https://www.instagram.com/publisher/" }, new())
            .IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("teplofest")]
    [InlineData("teplostore_2022")]
    public void Describe_ShouldExposeOneBoundProfileOnTheSharedHost_WhenSourceIsAPublisher(string username)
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
    public void ValidatePipeline_ShouldFail_WhenProfileScopeIsInvalid(string? url)
    {
        new InstagramSourceAdapter().ValidatePipeline(ContentSource(), new() { Url = url }, new()).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ValidatePipeline_ShouldFail_WhenScopeRestrictsThePathOrAddsParameters()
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
    public void ValidatePipeline_ShouldFail_WhenPageSizeOrPageCountIsOutOfRange(int pageSize, int maxPages)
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
    public void CanServe_ShouldReturnFalse_WhenHandleOrPlatformIsInvalid(string handle)
    {
        var adapter = new InstagramSourceAdapter();
        adapter.CanServe(ContentSource(handle)).Should().BeFalse();
        adapter.CanServe(ContentSource() with { PlatformInstanceType = PlatformInstanceType.Other }).Should().BeFalse();
    }

    private static ContentSourceModel ContentSource(string handle = "www.instagram.com")
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri($"https://www.instagram.com/{handle}/"), ReadMethod = ContentSourceReadMethod.Api,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }
}
