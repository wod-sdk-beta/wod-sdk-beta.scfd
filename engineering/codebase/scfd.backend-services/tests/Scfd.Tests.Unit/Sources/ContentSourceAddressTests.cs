using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Sources;

public sealed class ContentSourceAddressTests
{
    private static readonly ContentSourceModel Publisher = new()
    {
        Name = "Test source",
        ContentPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Key = "teplofest_instagram", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri("https://www.instagram.com/teplofest/"),
        ReadMethod = ContentSourceReadMethod.Api,

        IsAiAllowed = false, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "default", CapabilityPolicy = new(), Status = default,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
    private static readonly AdapterDescriptor Profile = new()
    {
        SourceUrl = "https://www.instagram.com/teplofest/", HostKey = "www.instagram.com", Steps = [],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>(),
    };

    [Fact]
    public void Resolve_ShouldUseTheSharedOriginAndKeepTheIdentity_WhenTheSourceIsAProfile()
    {
        var address = ContentSourceAddress.Resolve(Publisher, Profile);

        address.Should().NotBeNull();
        address!.HostKey.Should().Be("www.instagram.com");
        ContentSourceAddress.Resolve(Publisher, Profile with { HostKey = null }).Should().Be(address);
        Publisher.Key.Should().Be("teplofest_instagram");
        RunPlanner.IsInScope("https://www.instagram.com/p/123/", Publisher, new(), Profile).Should().BeTrue();
    }

    [Theory]
    [InlineData("https://evil.example/teplofest/")]
    [InlineData("http://www.instagram.com/teplofest/")]
    [InlineData("https://www.instagram.com:8443/teplofest/")]
    [InlineData("https://user@www.instagram.com/teplofest/")]
    public void IsInScope_ShouldReturnFalse_WhenHostSchemePortOrCredentialsDifferFromTheDeclaredOrigin(string target)
    {
        RunPlanner.IsInScope(target, Publisher, new(), Profile).Should().BeFalse();
        RunPlanner.IsInScope(target, Publisher, new() { Url = target }, Profile).Should().BeFalse();
    }

    [Theory]
    [InlineData("/teplofest/", "www.instagram.com")]
    [InlineData("ftp://www.instagram.com/teplofest/", "www.instagram.com")]
    [InlineData("https://user@www.instagram.com/teplofest/", "www.instagram.com")]
    [InlineData("https://www.instagram.com/teplofest/?token=value", "www.instagram.com")]
    [InlineData("https://www.instagram.com/teplofest/#part", "www.instagram.com")]
    [InlineData("https://www.instagram.com/teplofest/", "teplofest")]
    [InlineData("https://www.instagram.com/teplofest/", "www.instagram.com:443")]
    [InlineData(null, "teplofest")]
    public void Resolve_ShouldReturnNull_WhenTheDescriptorIsMalformedOrConflicting(string? url, string host)
    {
        var descriptor = Profile with { SourceUrl = url, HostKey = host };
        ContentSourceAddress.Resolve(Publisher, descriptor).Should().BeNull();
        RunPlanner.IsInScope(Profile.SourceUrl!, Publisher, new(), descriptor).Should().BeFalse();
    }

    [Fact]
    public void IsInScope_ShouldKeepHttpAndExplicitPortBehavior_WhenTheSourceIsALegacyHost()
    {
        var source = Publisher with
        {
            Key = "example_test_website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://example.test/"), ReadMethod = ContentSourceReadMethod.Sitemap,
        };
        ContentSourceAddress.Resolve(source, null)!.HostKey.Should().Be("example.test");
        RunPlanner.IsInScope("http://example.test/path", source, new()).Should().BeTrue();
        RunPlanner.IsInScope("https://example.test:8443/path", source, new()).Should().BeFalse();
        RunPlanner.IsInScope("https://example.test:8443/path", source,
            new() { Url = "https://example.test:8443/start" }).Should().BeTrue();
        RunPlanner.IsInScope("https://evil.example/path", source, new()).Should().BeFalse();
    }

    [Fact]
    public void IsInScope_ShouldApplyThePathRestrictionSeparatelyFromTheDeclaredOrigin()
    {
        var scope = new PipelineScope { Url = Profile.SourceUrl, IsRestrictedToPath = true };
        RunPlanner.IsInScope("https://www.instagram.com/teplofest/page2", Publisher, scope, Profile).Should().BeTrue();
        RunPlanner.IsInScope("https://www.instagram.com/teplostore_2022/", Publisher, scope, Profile).Should().BeFalse();
        RunPlanner.IsInScope(Profile.SourceUrl!, Publisher, new() { Url = "https://evil.example/" }, Profile).Should().BeFalse();
    }
}
