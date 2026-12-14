using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Tests.Integration.Posts;

[Collection("Post delivery transactions")]
public sealed class PostMediaRefreshTests
{
    [Fact]
    public async Task Unchanged_capture_recovers_initially_missing_media_and_records_its_provenance()
    {
        await using var host = await PostHost.StartAsync();
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        }));
        var capture = PostStoreTests.Capture(host, "missing-media", "A stable caption initially returned without a usable image URL.");
        var envelope = PostStoreTests.Envelope("Missing image", capture.ContentProjection) with { Media = [] };
        var first = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope));

        first.Post.Base.Media.Should().BeEmpty();
        first.Post.FieldSources.Should().NotContainKey("media");
        host.Clock.Advance(TimeSpan.FromHours(1));

        var recovered = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("available") }));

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
    public async Task Unchanged_capture_refreshes_signed_media_without_revision_or_delivery_and_rejects_older_references()
    {
        await using var host = await PostHost.StartAsync();
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        }));
        var capture = PostStoreTests.Capture(host, "signed-media", "A stable caption whose signed media URL changes independently.");
        var envelope = PostStoreTests.Envelope("Signed image", capture.ContentProjection) with { Media = Media("old") };
        var first = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope));
        host.Clock.Advance(TimeSpan.FromHours(2));
        var refreshed = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("fresh") }));

        refreshed.IsUpdated.Should().BeFalse();
        refreshed.CaptureId.Should().BeNull();
        refreshed.Post.Base.Media.Should().Equal(Media("fresh"));
        refreshed.Post.Revision.Should().Be(first.Post.Revision);
        refreshed.Post.LastUpdatedAtUtc.Should().Be(first.Post.LastUpdatedAtUtc);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event")).Should().Be(1);

        var older = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = capture.CapturedAtUtc.AddHours(1) }, envelope));

        older.Post.Base.Media.Should().Equal(Media("fresh"));
    }

    [Fact]
    public async Task Refresh_updates_only_the_link_that_supplies_the_resolved_media()
    {
        await using var host = await PostHost.StartAsync();
        Guid otherSource = await host.ContentSourceAsync("organizer.example");
        var capture = PostStoreTests.Capture(host, "shared-image", "A shared event with independently refreshed media references.")
            with { OriginKey = "https://organizer.example/event/42" };
        var envelope = PostStoreTests.Envelope("Event", capture.ContentProjection) with { Media = Media("primary") };
        var primary = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope));
        // Authority no longer breaks a capture-time tie; the second link is captured earlier, the first supplies media.
        var otherCapture = capture with { Url = "https://organizer.example/shared-image", CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(-1) };
        var other = PostHost.Value(await host.Posts.SaveCaptureAsync(otherSource, null,
            otherCapture, envelope with { Media = Media("secondary") }));

        other.Post.Id.Should().Be(primary.Post.Id);
        other.Post.FieldSources["media"].Should().Be(primary.LinkId, "the link that first supplied the media keeps supplying it");
        host.Clock.Advance(TimeSpan.FromHours(1));

        var secondary = PostHost.Value(await host.Posts.SaveCaptureAsync(otherSource, null,
            otherCapture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("secondary-fresh") }));

        secondary.Post.Base.Media.Should().Equal(Media("primary"));

        var refreshed = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope with { Media = Media("primary-fresh") }));

        refreshed.Post.Base.Media.Should().Equal(Media("primary-fresh"));
        refreshed.Post.Revision.Should().Be(other.Post.Revision);
    }

    private static PostMedia[] Media(string signature) =>
        [new() { Type = MediaType.Image, Url = "https://images.cdninstagram.com/image.jpg?signature=" + signature }];
}
