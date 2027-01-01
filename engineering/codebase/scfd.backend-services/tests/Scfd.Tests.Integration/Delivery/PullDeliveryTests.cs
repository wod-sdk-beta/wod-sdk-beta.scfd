using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Integration.Delivery;

[Collection("Post delivery transactions")]
public sealed class PullDeliveryTests
{
    [Fact]
    public async Task Pull_ShouldSendUnmatched_WhenAMatchedPostIsReExtractedIntoAnArticle()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { FilterKey = "tag:fashion" })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "fair", "Fashion fair for garment makers.");
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            PostStoreTests.Envelope("Fashion fair", capture.ContentProjection) with { SourceTags = ["fashion"] })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var article = capture with { CapturedAtUtc = host.Clock.GetUtcNow(), ContentProjection = "A report on last year's fair." };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, article,
            PostStoreTests.Envelope("Fair report", article.ContentProjection) with { Type = PostType.News })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var corrected = article with { CapturedAtUtc = host.Clock.GetUtcNow(), ContentProjection = "A corrected report on last year's fair." };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, corrected,
            PostStoreTests.Envelope("Fair report", corrected.ContentProjection) with { Type = PostType.News })).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched);
        page.Data.Should().OnlyContain(item => item.PostId == saved.Post.Id);
        page.Data[1].Revision.Should().Be(2);
        page.Data[1].Reason.Should().Be("ingest");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE type='post.unmatched'")).Should().Be(1);
    }

    [Fact]
    public async Task Pull_ShouldWaitAtSnapshotHorizon_WhenAnEarlierTransactionCommitsLate()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        await using var earlier = new NpgsqlConnection(host.ConnectionString);
        await using var later = new NpgsqlConnection(host.ConnectionString);
        await earlier.OpenAsync(); await later.OpenAsync();
        await using var earlierTransaction = await earlier.BeginTransactionAsync();
        await InsertEventAsync(earlier, earlierTransaction, subscription.Id, "earlier", host.Clock.GetUtcNow());
        await using (var laterTransaction = await later.BeginTransactionAsync())
        {
            await InsertEventAsync(later, laterTransaction, subscription.Id, "later", host.Clock.GetUtcNow());
            await laterTransaction.CommitAsync();
        }

        var waiting = (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow();

        waiting.Data.Should().BeEmpty();

        await earlierTransaction.CommitAsync();
        var resumed = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 2, waiting.Next);

        resumed.Data.Select(item => item.ItemId).Should().Equal("earlier", "later");
    }

    [Theory]
    [InlineData("9", "10")]
    [InlineData("10", "9")] // The row written last belongs to the earlier transaction: the cursor still has to reach it.
    public async Task Pull_ShouldOrderTransactionIdsNumerically_WhenTheirDigitCountsDiffer(string writtenFirst, string writtenLast)
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        foreach (var transactionId in new[] { writtenFirst, writtenLast })
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO scfd.subscription_event(tx,subscription_id,event_id,item_id,type,revision,occurred_at,payload)
                VALUES(CAST(@tx AS xid8),@subscription,@event,@item,'post.changed',@revision,@at,'{}')
                """, connection);
            command.Parameters.AddWithValue("tx", transactionId);
            command.Parameters.AddWithValue("subscription", subscription.Id);
            command.Parameters.AddWithValue("event", Guid.NewGuid());
            command.Parameters.AddWithValue("item", "transaction-" + transactionId);
            command.Parameters.AddWithValue("revision", transactionId == "9" ? 1 : 2);
            command.Parameters.AddWithValue("at", host.Clock.GetUtcNow());
            await command.ExecuteNonQueryAsync();
        }

        var first = await host.PullUntilAsync(subscription.Id, page => page.HasMore, limit: 1);

        first.Data.Should().ContainSingle(); first.Data[0].Revision.Should().Be(1);
        first.Data[0].ItemId.Should().Be("transaction-9");

        var second = (await host.Delivery.PullAsync(subscription.Id, first.Next, limit: 1)).ValueOrThrow();

        second.Data.Should().ContainSingle(); second.Data[0].Revision.Should().Be(2);
        second.Data[0].ItemId.Should().Be("transaction-10");
        (await host.Delivery.PullAsync(subscription.Id, second.Next)).ValueOrThrow().Data.Should().BeEmpty();
    }

    [Fact]
    public async Task Pull_ShouldProjectEventSchema_WhenSubscriberRequestsEvents()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { Schema = "wod.event.v1" })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "event", "An event description.");
        var envelope = PostStoreTests.Envelope("Event", capture.ContentProjection) with
        {
            Extras = new Dictionary<string, System.Text.Json.JsonElement>
            {
                ["event"] = System.Text.Json.JsonSerializer.SerializeToElement(new
                {
                    schema = "wod.event.v1", title = "Event",
                    links = new[] { new { url = "https://organizer.example/register", rel = "registration" } },
                }),
            },
        };
        var post = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);

        page.Data[0].Data!.Value.GetProperty("schema").GetString().Should().Be("wod.event.v1");
        page.Data[0].Data!.Value.GetProperty("postId").GetGuid().Should().Be(post.Post.Id);
        page.Data[0].Data!.Value.GetProperty("revision").GetInt32().Should().Be(1);
        page.Data[0].Data!.Value.GetProperty("links")[0].GetProperty("url").GetString().Should().Be(capture.Url);
        page.Data[0].Data!.Value.GetProperty("contentLinks")[0].GetProperty("url").GetString().Should().Be("https://organizer.example/register");
        page.Data[0].Data!.Value.GetProperty("contentLinks")[0].GetProperty("rel").GetString().Should().Be("registration");
    }

    [Fact]
    public async Task Pull_ShouldReturnTheSameEventIdsAndSources_WhenAnOldCursorResumesAfterThePostGainedASource()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        const string origin = "https://organizer.example/fair/1";
        async Task SaveAsync(
            Guid contentSourceId,
            string domain,
            string text)
        {
            host.Clock.Advance(TimeSpan.FromHours(1));
            var capture = PostStoreTests.Capture(host, "fair", text, domain) with { OriginKey = origin };
            (await host.Posts.SaveCaptureAsync(contentSourceId, null, capture, PostStoreTests.Envelope("Fair", text))).ValueOrThrow();
        }

        await SaveAsync(host.ContentSourceId, "mstar.uz", "A fashion fair.");
        var first = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);
        await SaveAsync(host.ContentSourceId, "mstar.uz", "A fashion fair, now in December.");
        var second = await host.ContentSourceAsync("other.example");
        await SaveAsync(second, "other.example", "A fashion fair, now in December.");
        await SaveAsync(second, "other.example", "A fashion fair, moved to January.");
        await SaveAsync(host.ContentSourceId, "mstar.uz", "A fashion fair, moved to February.");
        int stored = (int)await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event");

        var all = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == stored);
        var resumed = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == stored - 1, first.Next);

        stored.Should().BeGreaterThan(2);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT content_source_id) FROM scfd.post_links")).Should().Be(2);
        resumed.Data.Select(Identity).Should().Equal(all.Data.Skip(1).Select(Identity));
        Identity(all.Data[0]).Should().Be(Identity(first.Data[0]), "an event keeps the id, link and content it was written with");
    }

    private static (Guid, string, DeliveryEventType, int?, Guid?, string) Identity(DeliveryEvent item)
    {
        return (item.EventId, item.ItemId, item.Type, item.Revision, item.LinkId, item.Data!.Value.GetRawText());
    }

    [Fact]
    public async Task Pull_ShouldProjectManuallyEnteredEvent_WhenNoStoredProjectionExists()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with
        {
            Schema = PostEnvelopeConstants.EventSchema,
        })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "manual-event", "Fashion week, 17 November") with
        {
            Body = ReadOnlyMemory<byte>.Empty,
        };
        var envelope = PostStoreTests.Envelope("Fashion week", capture.ContentProjection) with
        {
            Type = PostType.Event, Text = null,
            Dates = [new() { RoleType = DateRoleType.Start, Value = "2026-11-17", PrecisionLevel = DatePrecisionLevel.Day }],
        };
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);

        var data = page.Data.Single().Data!.Value;
        data.GetProperty("schema").GetString().Should().Be(PostEnvelopeConstants.EventSchema);
        data.GetProperty("postId").GetGuid().Should().Be(saved.Post.Id);
        data.GetProperty("starts").GetProperty("value").GetString().Should().Be("2026-11-17");
        page.Data.Single().PipelineId.Should().Be(host.PipelineId);
        data.GetProperty("mapping").GetProperty("schema").GetString().Should().Be(PostEnvelopeConstants.EventSchema);
        data.GetProperty("mapping").GetProperty("rules").GetString().Should().NotBeNullOrEmpty();
        var evidence = data.GetProperty("capture");
        evidence.GetProperty("captureId").GetString().Should().NotBeNullOrEmpty();
        evidence.GetProperty("capturedAtUtc").GetString().Should().NotBeNullOrEmpty();
        evidence.GetProperty("url").GetString().Should().Be(capture.Url);
    }

    [Fact]
    public async Task Pull_ShouldNameTheCopiedFile_WhenAnImageHasAStoredCopy()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { Schema = PostEnvelopeConstants.EventSchema })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "event-with-images", "Fashion week, 17 November");
        var copied = new PostMedia { Type = MediaType.Image, Url = "https://mstar.uz/media/poster.jpg" };
        var waiting = new PostMedia { Type = MediaType.Image, Url = "https://mstar.uz/media/second.jpg" };
        var video = new PostMedia { Type = MediaType.Video, Url = "https://mstar.uz/media/clip.mp4" };
        var envelope = PostStoreTests.Envelope("Fashion week", capture.ContentProjection) with
        {
            Type = PostType.Event, Text = null, Media = [copied, waiting, video],
        };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();
        var file = Guid.NewGuid();
        await InsertAssetAsync(host, host.ContentSourceId, "image", copied.Url, file);
        await InsertAssetAsync(host, host.ContentSourceId, "image", waiting.Url, null);
        await InsertAssetAsync(host, host.ContentSourceId, "image", video.Url, Guid.NewGuid());

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);

        var media = page.Data.Single().Data!.Value.GetProperty("media").EnumerateArray().ToArray();
        media.Select(item => item.GetProperty("url").GetString()).Should().Equal(copied.Url, waiting.Url, video.Url);
        media[0].GetProperty("fileRef").GetString().Should().Be(file.ToString("D"));
        media[1].GetProperty("fileRef").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "its copy is not made yet");
        media[2].GetProperty("fileRef").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "only an image carries a copy");
    }

    [Fact]
    public async Task Pull_ShouldKeepFileRefNull_WhenNoContentSourceOfThePostHoldsACopy()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { Schema = PostEnvelopeConstants.EventSchema })).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "event-without-copy", "Fashion week, 17 November");
        var poster = new PostMedia { Type = MediaType.Image, Url = "https://mstar.uz/media/poster.jpg" };
        var envelope = PostStoreTests.Envelope("Fashion week", capture.ContentProjection) with
        {
            Type = PostType.Event, Text = null, Media = [poster],
        };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();
        var other = await host.ContentSourceAsync("other.example");
        await InsertAssetAsync(host, other, "image", poster.Url, Guid.NewGuid());

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);

        var media = page.Data.Single().Data!.Value.GetProperty("media").EnumerateArray().Single();
        media.GetProperty("url").GetString().Should().Be(poster.Url);
        media.GetProperty("fileRef").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "a copy another source made is not this post's");
    }

    private static async Task InsertAssetAsync(
        PostHost host,
        Guid contentSourceId,
        string kind,
        string url,
        Guid? file)
    {
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,file_id) VALUES(@id,@source,@kind,@url,@file)", connection);
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("source", contentSourceId);
        command.Parameters.AddWithValue("kind", kind);
        command.Parameters.AddWithValue("url", url);
        command.Parameters.AddWithValue("file", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)file ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    private static SubscriptionDeclaration Declaration(PostHost host)
    {
        return new()
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
            Context = new Dictionary<string, string> { ["catalog"] = "events" },
        };
    }

    private static async Task InsertEventAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        string item,
        DateTimeOffset at)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,payload)
            VALUES(@subscription,@event,@item,'post.new',@at,'{}')
            """, connection, transaction);
        command.Parameters.AddWithValue("subscription", subscriptionId);
        command.Parameters.AddWithValue("event", Guid.NewGuid());
        command.Parameters.AddWithValue("item", item);
        command.Parameters.AddWithValue("at", at);
        await command.ExecuteNonQueryAsync();
    }
}
