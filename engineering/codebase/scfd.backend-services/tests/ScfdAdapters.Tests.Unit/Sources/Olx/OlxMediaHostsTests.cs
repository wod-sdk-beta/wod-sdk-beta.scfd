using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins the image hosts a source declares: olxcdn.com for OLX, none widened for any other reader.</summary>
public sealed class OlxMediaHostsTests
{
    [Fact]
    public void Describe_ShouldDeclareTheOlxCdnWithTheFirstSixImagesAndATwoSecondGap()
    {
        var media = new OlxSourceAdapter().Describe(ContentSource("www.olx.uz")).Media;

        media.Should().NotBeNull();
        media!.Domains.Should().Equal("olxcdn.com");
        media.Limit.Should().Be(6);
        media.MinDelay.Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Describe_OfOtherReaders_ShouldDeclareNoMedia_SoTheyCopyOnlyTheirOwnHost()
    {
        new AfishaSourceAdapter().Describe(ContentSource("afisha.uz")).Media.Should().BeNull();
    }

    private static ContentSourceModel ContentSource(string handle)
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri($"https://{handle}/"), ReadMethod = ContentSourceReadMethod.Sitemap,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }
}
