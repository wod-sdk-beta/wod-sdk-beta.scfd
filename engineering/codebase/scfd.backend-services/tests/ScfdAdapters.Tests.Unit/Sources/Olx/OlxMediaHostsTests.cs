using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins the image hosts a source declares: OLX serves its photos from olxcdn.com, and no other reader widens its own host.</summary>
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
        Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", Type = PostSourceType.Web, Url = new Uri($"https://{handle}/"), ReadMethod = PostSourceReadMethod.Sitemap,
        Permission = PostSourcePermission.Open, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new(),
        Status = PostSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
