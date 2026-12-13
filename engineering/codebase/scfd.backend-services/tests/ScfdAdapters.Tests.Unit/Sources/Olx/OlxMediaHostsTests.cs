using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins the image hosts a source declares: olxcdn.com for OLX, none widened for any other reader.</summary>
public sealed class OlxMediaHostsTests
{
    [Fact]
    public void Describe_ShouldDeclareTheOlxCdnWithTheFirstSixImagesAndATwoSecondGap()
    {
        var media = new OlxSourceAdapter().Describe(PostSource("www.olx.uz")).Media;

        media.Should().NotBeNull();
        media!.Domains.Should().Equal("olxcdn.com");
        media.Limit.Should().Be(6);
        media.MinDelay.Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Describe_OfOtherReaders_ShouldDeclareNoMedia_SoTheyCopyOnlyTheirOwnHost()
    {
        new AfishaSourceAdapter().Describe(PostSource("afisha.uz")).Media.Should().BeNull();
    }

    private static PostSourceModel PostSource(string handle) => new()
    {
        PostPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", Type = PostSourceType.Web, Url = new Uri($"https://{handle}/"), ReadMethod = ContentSourceReadMethod.Sitemap,
        Permission = PostSourcePermission.Open, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new(),
        Status = PostSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
