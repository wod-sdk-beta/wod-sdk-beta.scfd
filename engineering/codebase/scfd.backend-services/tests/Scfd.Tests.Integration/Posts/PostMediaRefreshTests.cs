using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Tests.Integration.Posts;

[Collection("Post delivery transactions")]
public sealed class PostMediaRefreshTests
{
    [Fact]
    public async Task SaveCapture_ShouldRecoverMissingMediaAndItsProvenance_WhenTheCaptureIsUnchanged()
    {
        await using var host = await PostHost.StartAsync();
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "missing-media", "A stable caption initially returned without a usable image URL.");
        var envelope = PostStoreTests.Envelope("Missing image", capture.ContentProjection) with { Media = [] };
        var first = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();

        first.Post.Base.Media.Should().BeEmpty();
        first.Post.FieldSources.Should().NotContainKey("media");
        host.Clock.Advance(TimeSpan.FromHours(1));

        var recovered = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("available") })).ValueOrThrow();

        recovered.IsUpdated.Should().BeFalse();
        recovered.CaptureId.Should().BeNull();
        recovered.Post.Base.Media.Should().Equal(Media("available"));
        recovered.Post.FieldSources["media"].Should().Be(first.LinkId);
        recovered.Post.Revision.Should().Be(first.Post.Revision);
        recovered.Post.LastUpdatedAtUtc.Should().Be(first.Post.LastUpdatedAtUtc);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event")).Should().Be(1);
    }

    [Fact]
    public async Task SaveCapture_ShouldRefreshSignedMediaWithoutARevisionOrDelivery_WhenTheCaptureIsUnchanged()
    {
        await using var host = await PostHost.StartAsync();
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "signed-media", "A stable caption whose signed media URL changes independently.");
        var envelope = PostStoreTests.Envelope("Signed image", capture.ContentProjection) with { Media = Media("old") };
        var first = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(2));
        var refreshed = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("fresh") })).ValueOrThrow();

        refreshed.IsUpdated.Should().BeFalse();
        refreshed.CaptureId.Should().BeNull();
        refreshed.Post.Base.Media.Should().Equal(Media("fresh"));
        refreshed.Post.Revision.Should().Be(first.Post.Revision);
        refreshed.Post.LastUpdatedAtUtc.Should().Be(first.Post.LastUpdatedAtUtc);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event")).Should().Be(1);

        var older = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = capture.CapturedAtUtc.AddHours(1) }, envelope)).ValueOrThrow();

        older.Post.Base.Media.Should().Equal(Media("fresh"));
    }

    [Fact]
    public async Task SaveCapture_ShouldRefreshMediaOnlyFromTheSupplyingLink_WhenTwoLinksShareAPost()
    {
        await using var host = await PostHost.StartAsync();
        Guid otherSource = await host.ContentSourceAsync("organizer.example");
        var capture = PostStoreTests.Capture(host, "shared-image", "A shared event with independently refreshed media references.")
            with { OriginKey = "https://organizer.example/event/42" };
        var envelope = PostStoreTests.Envelope("Event", capture.ContentProjection) with { Media = Media("primary") };
        var primary = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();
        // Authority no longer breaks a capture-time tie; the second link is captured earlier, the first supplies media.
        var otherCapture = capture with { Url = "https://organizer.example/shared-image", CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(-1) };
        var other = (await host.Posts.SaveCaptureAsync(otherSource, null,
            otherCapture, envelope with { Media = Media("secondary") })).ValueOrThrow();

        other.Post.Id.Should().Be(primary.Post.Id);
        other.Post.FieldSources["media"].Should().Be(primary.LinkId, "the link that first supplied the media keeps supplying it");
        host.Clock.Advance(TimeSpan.FromHours(1));

        var secondary = (await host.Posts.SaveCaptureAsync(otherSource, null,
            otherCapture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("secondary-fresh") })).ValueOrThrow();

        secondary.Post.Base.Media.Should().Equal(Media("primary"));

        var refreshed = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("primary-fresh") })).ValueOrThrow();

        refreshed.Post.Base.Media.Should().Equal(Media("primary-fresh"));
        refreshed.Post.Revision.Should().Be(other.Post.Revision);
    }

    private static PostMedia[] Media(string signature)
    {
        return [new()
        {
            Type = MediaType.Image,
            Url = "https://images.cdninstagram.com/image.jpg?signature=" + signature
        }];
    }
}
