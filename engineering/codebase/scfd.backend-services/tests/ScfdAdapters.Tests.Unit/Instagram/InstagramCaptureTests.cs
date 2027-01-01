using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;

namespace ScfdAdapters.Tests.Unit.Instagram;

public sealed class InstagramCaptureTests
{
    [Fact]
    public void Read_ShouldUseChildrenOnceAndKeepVideoPreviews_WhenRecordIsACarousel()
    {
        var record = JsonSerializer.SerializeToElement(new
        {
            id = "123", permalink = "https://www.instagram.com/p/Carousel/", media_type = "CAROUSEL_ALBUM",
            media_url = "https://scontent.cdninstagram.com/first.jpg",
            children = new { data = new object[]
            {
                new { id = "124", media_type = "IMAGE", media_url = "https://scontent.cdninstagram.com/first.jpg" },
                new { id = "125", media_type = "VIDEO", thumbnail_url = "https://scontent.cdninstagram.com/preview.jpg" },
            } },
        });
        var capture = InstagramCaptureReader.Read(record, "publisher", "https://www.instagram.com/publisher/", DateTimeOffset.UtcNow)!;
        capture.Media.Select(media => media.Url).Should().Equal("https://scontent.cdninstagram.com/first.jpg", "https://scontent.cdninstagram.com/preview.jpg");
        capture.Media.Select(media => media.Position).Should().Equal(0, 1);
    }

    [Fact]
    public async Task Read_ShouldKeepPostTimeWithoutEventDatesAndRequireReview_WhenCaptionAnnouncesACall()
    {
        var capture = InstagramCaptureReader.Read(Media("Open call for designers: Fashion Week Tashkent. Applications open.", 5),
            "teplofest", "https://www.instagram.com/teplofest/", DateTimeOffset.UtcNow)!;
        capture.ExternalKey.Should().Be("instagram:123");
        capture.PublishedAtUtc.Should().NotBeNull();
        capture.Warnings.Should().Contain(warning => warning.Contains("publication time"));

        var result = await new RulesPostExtractor().ExtractAsync(capture, new());
        var envelope = ((WoD.Sdk.Beta.Be.Foundation.Results.Result<PostEnvelope>.Success)result).Value;
        envelope.Type.Should().Be(PostType.Event);
        envelope.Dates.Should().BeEmpty();
        new OcharoFashionFilter().IsMatch(envelope).Should().BeTrue();
        envelope.Extras["schemaOrg"].GetProperty("instagram").GetProperty("isReviewRequired").GetBoolean().Should().BeTrue();
        Encoding.UTF8.GetString(capture.Body.Span).Should().NotContain("access_token").And.NotContain("like_count").And.NotContain("paging");
    }

    [Fact]
    public void Read_ShouldChangeContentProjectionOnlyForCaptionEdits_WhenEngagementAlsoChanges()
    {
        var first = InstagramCaptureReader.Read(Media("Join us at the handmade market", 1), "teplofest", "https://www.instagram.com/teplofest/", DateTimeOffset.UtcNow)!;
        var changedMetrics = InstagramCaptureReader.Read(Media("Join us at the handmade market", 999), "teplofest", first.RequestUrl, DateTimeOffset.UtcNow)!;
        var edited = InstagramCaptureReader.Read(Media("Join us at the handmade market — new venue", 999), "teplofest", first.RequestUrl, DateTimeOffset.UtcNow)!;
        first.ContentProjection.Should().Be(changedMetrics.ContentProjection);
        first.ContentProjection.Should().NotBe(edited.ContentProjection);
        first.ContentProjection.Should().NotContain("cdninstagram").And.NotContain("signature");
    }

    [Theory]
    [InlineData("https://attacker.example/p/abc/")]
    [InlineData("https://www.instagram.com/accounts/login/")]
    [InlineData("https://user:password@www.instagram.com/p/abc/")]
    public void Read_ShouldReturnNull_WhenUrlIsOffPlatformOrNotAPost(string url)
    {
        var record = JsonSerializer.SerializeToElement(new { id = "123", permalink = url });
        InstagramCaptureReader.Read(record, "teplofest", "https://www.instagram.com/teplofest/", DateTimeOffset.UtcNow).Should().BeNull();
    }

    [Theory]
    [InlineData("New designer collection now in store")]
    [InlineData("Fashion week highlights: tickets were sold out")]
    public async Task IsMatch_ShouldReturnFalse_WhenCaptionIsEditorialOrARecap(string caption)
    {
        var capture = InstagramCaptureReader.Read(Media(caption, 1), "teplofest", "https://www.instagram.com/teplofest/", DateTimeOffset.UtcNow)!;
        var result = await new RulesPostExtractor().ExtractAsync(capture, new());

        new OcharoFashionFilter().IsMatch(((WoD.Sdk.Beta.Be.Foundation.Results.Result<PostEnvelope>.Success)result).Value).Should().BeFalse();
    }

    [Fact]
    public void Read_ShouldNotSplitASurrogatePair_WhenCuttingALongFirstCaptionLine()
    {
        string head = new('x', 239);

        var capture = InstagramCaptureReader.Read(Media(head + "\U0001F600 and more", 1), "teplofest", "https://www.instagram.com/teplofest/", DateTimeOffset.UtcNow)!;

        capture.Structured[0].GetProperty("title").GetString().Should().Be(head);
    }

    internal static JsonElement Media(string caption, int likes)
    {
        return JsonSerializer.SerializeToElement(new
        {
            id = "123", caption, timestamp = "2026-10-27T10:00:00+0000",
            permalink = "https://www.instagram.com/p/Abc123/",
            media_type = "IMAGE", media_url = $"https://scontent.cdninstagram.com/post.jpg?signature={likes}", like_count = likes,
            paging = new { next = "https://graph.facebook.com?access_token=must-not-persist" },
        });
    }
}
