using System.Text.Json;
using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Checks what a pipeline receives that comes to a post after the post and its answer were stored.</summary>
[Collection("Post delivery transactions")]
public sealed class LateFinderDeliveryTests
{
    private const string Text = "Two rooms near the centre.";

    [Fact]
    public async Task FindingAStoredPost_ShouldSendItsStoredAnswer_RightAfterPostNew()
    {
        await using var host = await PostHost.StartAsync();
        var (capture, post) = await SaveFoundAsync(host);
        var holder = await SubscribeAsync(host, host.PipelineId);
        await AnswerAsync(host, post, "first");
        var late = await LatePipelineAsync(host);

        await FindAsync(host, late.Pipeline, capture);

        var events = (await host.PullUntilAsync(late.Subscription, page => page.Data.Count >= 2)).Data;
        events.Select(item => (item.PostId, item.Type)).Should().Equal((post.Id, DeliveryEventType.PostNew), (post.Id, DeliveryEventType.PostExtracted));
        events[0].Data!.Value.GetProperty("base").GetProperty("extras").TryGetProperty(ListingAiExtras.Key, out _).Should().BeFalse("only the answer's event carries it");
        Answers(events).Should().Equal((1, "first"));
        (await TypesAsync(host, holder, atLeast: 2)).Should().Equal([DeliveryEventType.PostNew, DeliveryEventType.PostExtracted], "the holder had both already");
    }

    [Fact]
    public async Task FindingAStoredPost_ShouldNotSwallowTheNextAnswer_WhenThePriceMovedAfterTheStoredOne()
    {
        await using var host = await PostHost.StartAsync();
        var (capture, post) = await SaveFoundAsync(host);
        await AnswerAsync(host, post, "first");
        var late = await LatePipelineAsync(host);

        await FindAsync(host, late.Pipeline, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(1), ContentProjection = "600 USD" }, price: 600);
        var moved = (await host.Posts.GetPostAsync(post.Id)).ValueOrThrow();
        moved.Revision.Should().Be(2);
        await AnswerAsync(host, moved, "second");

        var events = (await host.PullUntilAsync(late.Subscription, page => page.Data.Count >= 3)).Data;
        events.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted, DeliveryEventType.PostExtracted);
        Answers(events).Should().Equal((1, "first"), (2, "second"));
    }

    [Fact]
    public async Task FindingAStoredPost_ShouldSendNoAnswer_WhenItsTextChangedSince()
    {
        await using var host = await PostHost.StartAsync();
        var (capture, post) = await SaveFoundAsync(host);
        await AnswerAsync(host, post, "first");
        var late = await LatePipelineAsync(host);

        await FindAsync(host, late.Pipeline, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(1), ContentProjection = "Another text" }, text: "Another text");

        (await TypesAsync(host, late.Subscription, atLeast: 1)).Should().Equal(DeliveryEventType.PostNew);
    }

    [Fact]
    public async Task ReturningPost_ShouldBringItsStoredAnswer_ToASubscriberThatNeverSawIt()
    {
        await using var host = await PostHost.StartAsync();
        var (_, post) = await SaveFoundAsync(host);
        await AnswerAsync(host, post, "first");
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId, new LinkObservation
        {
            ExternalKey = "ad", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410,
        })).ValueOrThrow().Status.Should().Be(PostStatus.Gone);
        var late = await SubscribeAsync(host, host.PipelineId);

        (await host.Posts.ObserveLinkAsync(host.ContentSourceId, new LinkObservation
        {
            ExternalKey = "ad", SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200,
        })).ValueOrThrow().Status.Should().Be(PostStatus.Live);

        (await TypesAsync(host, late, atLeast: 2)).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted);
    }

    [Fact]
    public async Task DeclarePipeline_ShouldNotTakeALink_ThatAnUnrecordedRunCaptured()
    {
        await using var host = await PostHost.StartAsync();
        var (_, imported) = await ImportAsync(host, "imported");
        var (_, captured) = await ImportAsync(host, "captured");
        // As 093 leaves a link of a source with several pipelines whose run is no longer kept.
        await host.ScalarAsync<long>("WITH lost AS (DELETE FROM scfd.post_link_pipelines RETURNING 1) SELECT count(*) FROM lost");
        await host.ScalarAsync<Guid>("UPDATE scfd.captures SET run_id=gen_random_uuid() WHERE link_id=(SELECT id FROM scfd.post_links WHERE post_id=@post) RETURNING run_id", ("post", captured.Id));

        var late = await LatePipelineAsync(host, BackfillModeType.Live);

        (await host.PullUntilAsync(late.Subscription, page => page.Data.Count >= 1)).Data.Select(item => item.PostId).Should().Equal(imported.Id);
    }

    [Fact]
    public async Task RepeatedImport_ShouldReachAPipelineWithoutARow_WhileNoRunFoundTheLink()
    {
        await using var host = await PostHost.StartAsync();
        var (capture, post) = await ImportAsync(host);
        var late = await LatePipelineAsync(host);
        // As a pipeline stored without the link.
        await host.ScalarAsync<Guid>("DELETE FROM scfd.post_link_pipelines WHERE pipeline_id=@pipeline RETURNING pipeline_id", ("pipeline", late.Pipeline));

        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, Envelope("ad", Text, 500))).ValueOrThrow();

        (await host.PullUntilAsync(late.Subscription, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type))
            .Should().Equal((post.Id, DeliveryEventType.PostNew));
    }

    [Fact]
    public async Task Import_ShouldLockItsPipelinesInIdOrder_SoAWriterInThatOrderNeverDeadlocksWithIt()
    {
        await using var host = await PostHost.StartAsync();
        await LatePipelineAsync(host);
        // The lowest id lies last in the table and in the source's index, so only a stated order reads it first.
        var lowest = await host.ScalarAsync<Guid>("UPDATE scfd.pipelines SET scope_key='zz' WHERE id=(SELECT id FROM scfd.pipelines ORDER BY id LIMIT 1) RETURNING id");
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        async Task LockAsync(string rows)
        {
            await using var command = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE {rows} FOR UPDATE", writer, transaction);
            await command.ExecuteNonQueryAsync();
        }
        await LockAsync($"id='{lowest}'");

        var importing = ImportAsync(host);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        await LockAsync($"id<>'{lowest}'");
        await transaction.CommitAsync();

        await importing;
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(2);
    }

    [Fact]
    public async Task ListedImport_ShouldCountAsFound_AndReachNoPipelineDeclaredLater()
    {
        await using var host = await PostHost.StartAsync();
        await ImportAsync(host);
        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await connection.LockPostsAsync(transaction, CancellationToken.None);
            var listed = await PostgresLinkPipelineRepository.ReadListedAsync(connection, transaction, host.ContentSourceId, host.PipelineId, ["ad"], [], [], CancellationToken.None);
            listed.Should().ContainSingle();
            (await PostgresLinkPipelineRepository.AddRangeAsync(connection, transaction, listed, host.Clock.GetUtcNow(), CancellationToken.None))
                .Should().BeEmpty("the pipeline owned the link already");
            await transaction.CommitAsync();
        }

        var late = await LatePipelineAsync(host, BackfillModeType.Live);

        (await host.Delivery.PullAsync(late.Subscription)).ValueOrThrow().Data.Should().BeEmpty();
    }

    [Fact]
    public async Task DeclarePipeline_ShouldWaitForAPostWrite_SoNoImportIsMissed()
    {
        await using var host = await PostHost.StartAsync();
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);

        var declaring = host.Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = host.ContentSourceId, Scope = new PipelineScope { Url = "https://mstar.uz/late" } });
        await PostsLock.WaitForWaiterAsync(host);
        await transaction.CommitAsync();

        (await declaring).ValueOrThrow().ContentSourceId.Should().Be(host.ContentSourceId);
    }

    [Fact]
    public async Task NewerAnswer_ShouldReachTheHolder_WhenTheOlderOneWentOutAfterThePriceMoved()
    {
        await using var host = await PostHost.StartAsync();
        var (capture, original) = await SaveFoundAsync(host);
        var holder = await SubscribeAsync(host, host.PipelineId);
        var moved = await FindAsync(host, host.PipelineId, Repriced(capture), price: 600);
        moved.Revision.Should().Be(2);

        await AnswerAsync(host, original, "first");
        await AnswerAsync(host, moved, "second");

        var events = (await host.PullUntilAsync(holder, page => page.Data.Count >= 4)).Data;
        Answers(events).Should().Equal((1, "first"), (2, "second"));
    }

    [Fact]
    public async Task OlderAnswer_ShouldNeitherReplaceNorFollowTheNewerOne_WhenItArrivesLast()
    {
        await using var host = await PostHost.StartAsync();
        var (capture, original) = await SaveFoundAsync(host);
        var holder = await SubscribeAsync(host, host.PipelineId);
        var moved = await FindAsync(host, host.PipelineId, Repriced(capture), price: 600);

        await AnswerAsync(host, moved, "second");
        await AnswerAsync(host, original, "first");
        var late = await LatePipelineAsync(host);
        await FindAsync(host, late.Pipeline, Repriced(capture), price: 600);

        var found = (await host.PullUntilAsync(late.Subscription, page => page.Data.Count >= 2)).Data;
        Answers(found).Should().Equal((2, "second"));
        Answers((await host.PullUntilAsync(holder, page => page.Data.Count >= 3)).Data).Should().Equal((2, "second"));
    }

    /// <summary>Returns the next read of a saved ad, taken after its price moved.</summary>
    private static Capture Repriced(Capture capture)
    {
        return capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(1), ContentProjection = "600 USD ad" };
    }

    /// <summary>Saves a new post as an operator's import does: without a run.</summary>
    private static async Task<(Capture Capture, PostModel Post)> ImportAsync(PostHost host, string key = "ad")
    {
        var capture = PostStoreTests.Capture(host, key, $"500 USD {key}") with { CapturedAtUtc = host.Clock.GetUtcNow().AddMinutes(-30) };
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, Envelope(key, Text, 500))).ValueOrThrow();

        return (capture, saved.Post);
    }

    /// <summary>Saves a new post that a capture run of the host's own pipeline found.</summary>
    private static async Task<(Capture Capture, PostModel Post)> SaveFoundAsync(PostHost host)
    {
        var capture = PostStoreTests.Capture(host, "ad", "500 USD ad") with { CapturedAtUtc = host.Clock.GetUtcNow().AddMinutes(-30) };

        return (capture, await FindAsync(host, host.PipelineId, capture));
    }

    /// <summary>Saves a capture as a capture run of the pipeline does.</summary>
    internal static async Task<PostModel> FindAsync(
        PostHost host,
        Guid pipeline,
        Capture capture,
        string text = Text,
        decimal price = 500)
    {
        var run = await host.ScalarAsync<Guid>("""
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
            VALUES(gen_random_uuid(),@pipeline,'capture','manual',now(),now(),'completed','{}') RETURNING id
            """, ("pipeline", pipeline));

        return (await host.Posts.SaveCaptureAsync(host.ContentSourceId, run, capture, Envelope(capture.ExternalKey, text, price))).ValueOrThrow().Post;
    }

    /// <summary>Stores a done listing answer about a post's present title and text, as the extraction pass does.</summary>
    internal static Task AnswerAsync(
        PostHost host,
        PostModel post,
        string answer)
    {
        return AnswerAsync(host.Posts, post, answer);
    }

    /// <summary>Stores the answer through a given post broker.</summary>
    internal static Task AnswerAsync(
        IPostBroker posts,
        PostModel post,
        string answer)
    {
        return ((ModulePostBroker)posts).WriteExtractionAsync(
            new PostExtractionRecord(post.Id, PostTagsContent.Hash(post.Base), PostExtractionConstants.ListingUseCase, post.Revision, ExtractionStatus.Done, Error: null,
                PromptVersion: 1, PromptHash: null, InferenceId: null, Model: "test", new ValidatedExtraction(JsonSerializer.SerializeToElement(new { answer }), "announcement", []),
                Attempts: 1, RetryAtUtc: null, Claim: null, ReadAtUtc: null, CostMicroUsd: 5), CancellationToken.None);
    }

    /// <summary>Declares a second pipeline of the source, which owns no link a run found, and follows it.</summary>
    private static async Task<(Guid Pipeline, Guid Subscription)> LatePipelineAsync(PostHost host, BackfillModeType backfill = BackfillModeType.None)
    {
        var pipeline = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = host.ContentSourceId, Scope = new PipelineScope { Url = "https://mstar.uz/late" },
        })).ValueOrThrow().Id;

        return (pipeline, await SubscribeAsync(host, pipeline, backfill));
    }

    private static async Task<Guid> SubscribeAsync(
        PostHost host,
        Guid pipeline,
        BackfillModeType backfill = BackfillModeType.Live)
    {
        return (
            await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = host.TenantId, PipelineId = pipeline, BackfillModeType = backfill,
                Context = new Dictionary<string, string> { ["reader"] = Guid.NewGuid().ToString("N") },
            })).ValueOrThrow().Id;
    }

    private static async Task<IEnumerable<DeliveryEventType>> TypesAsync(
        PostHost host,
        Guid subscription,
        int atLeast)
    {
        return (await host.PullUntilAsync(subscription, page => page.Data.Count >= atLeast)).Data
            .Select(item => item.Type);
    }

    private static IEnumerable<(int Revision, string? Answer)> Answers(IEnumerable<DeliveryEvent> events)
    {
        return events.Where(item => item.Type == DeliveryEventType.PostExtracted)
            .Select(item => item.Data!.Value.GetProperty("base").GetProperty("extras").GetProperty(ListingAiExtras.Key))
            .Select(extras => (extras.GetProperty("revision").GetInt32(), extras.GetProperty("answer").GetProperty("answer").GetString()));
    }

    private static PostEnvelope Envelope(
        string title,
        string text,
        decimal price)
    {
        return PostStoreTests.Envelope(title, text) with
        {
            Prices = [new PostPrice { Amount = price, Currency = "USD" }]
        };
    }
}
