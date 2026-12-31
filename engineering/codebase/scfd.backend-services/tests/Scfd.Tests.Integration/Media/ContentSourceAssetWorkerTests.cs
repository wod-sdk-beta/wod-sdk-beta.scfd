using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scfd.Tests.Integration.Engine;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Media;

/// <summary>A host of the module alone copies its posts' images to Files once it asks for the worker.</summary>
public sealed class ContentSourceAssetWorkerTests
{
    private const string Poster = "https://mstar.uz/media/poster.png";

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aZfoAAAAASUVORK5CYII=");

    [Fact]
    public async Task Pull_ShouldNameTheCopiedFile_WhenTheHostAddsTheWorker()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSourceAssetWorker());
        var subscription = await CaptureAsync(host);

        await RunHostedServicesAsync(host, () => host.ScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM scfd.source_assets WHERE kind='image' AND file_id IS NOT NULL)"));

        var image = await PulledImageAsync(host, subscription);
        image.GetProperty("url").GetString().Should().Be(Poster);
        image.GetProperty("fileRef").ValueKind.Should().Be(JsonValueKind.String, "the worker copied the image before the page was pulled");
        var file = EngineHost.Data(await host.Services.GetRequiredService<IFileStoreBroker>().GetAsync(new FileId(Guid.Parse(image.GetProperty("fileRef").GetString()!))));
        (file.Size, file.Visibility).Should().Be((Png.Length, FileVisibility.Private));
    }

    [Fact]
    public async Task Pull_ShouldSendNoFileRefAndQueueNothing_WhenTheHostDoesNotAddTheWorker()
    {
        await using var host = await EngineHost.StartAsync();
        var subscription = await CaptureAsync(host);

        host.Services.GetServices<IHostedService>().Should().NotContain(service => service is ContentSourceAssetWorker);
        (await PulledImageAsync(host, subscription)).GetProperty("fileRef").ValueKind.Should().Be(JsonValueKind.Null);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(0);
    }

    [Fact]
    public async Task Worker_ShouldSetTheCutoffAndMissNoPost_WhenTheStoreWasMigratedWithoutAHost()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSourceAssetWorker());
        // What the deployment's migrate verb leaves: the migrations alone, and no host of the store has started.
        await host.ExecuteAsync("UPDATE scfd.source_image_policy SET collect_after=NULL");
        var firstPost = host.Clock.GetUtcNow();
        await CaptureAsync(host);
        host.Clock.Advance(TimeSpan.FromHours(1));

        await RunHostedServicesAsync(host, () => host.ScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM scfd.source_assets WHERE kind='image')"));

        (await host.ScalarAsync<DateTimeOffset>("SELECT collect_after FROM scfd.source_image_policy")).Should().Be(firstPost);
    }

    /// <summary>Stores a post with one image of its source's own host, for a subscription to its events.</summary>
    private static async Task<Guid> CaptureAsync(EngineHost host)
    {
        var (_, pipelineId, subscriptionId) = await host.RegisterAsync();
        host.Fetcher.Set("https://mstar.uz/", "", status: 404);
        host.Fetcher.Set("https://mstar.uz/favicon.ico", "", status: 404);
        host.Fetcher.Set(Poster, (request, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.Ok,
            Document = new FetchedDocument
            {
                RequestUrl = request.Uri, FinalUrl = request.Uri, StatusCode = 200, ContentType = "image/png", Body = Png, FetchedAtUtc = host.Clock.GetUtcNow(),
            },
        }));
        await using var scope = host.Services.CreateAsyncScope();
        var source = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetAllPipelinesAsync())
            .Single(pipeline => pipeline.Id == pipelineId).ContentSourceId;
        const string url = "https://mstar.uz/e/1";
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(source, null, new Capture
        {
            ExternalKey = "1", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = host.Clock.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes("text"), ContentProjection = "text", HttpStatus = 200, ContentType = "text/html",
        }, new PostEnvelope
        {
            Type = PostType.Event, Title = "Fashion week", Text = "text", Language = new PostLanguage { Code = "en" },
            Media = [new PostMedia { Type = MediaType.Image, Url = Poster }],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        }));

        return subscriptionId;
    }

    private static async Task<JsonElement> PulledImageAsync(EngineHost host, Guid subscriptionId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var page = await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>()
            .PullUntilAsync(subscriptionId, page => page.Data.Count == 1, cursor: null, limit: 100);

        return page.Data.Single().Data!.Value.GetProperty("media").EnumerateArray().Single();
    }

    /// <summary>Runs what the host registered to run beside it until a condition holds, or fails after a minute.</summary>
    private static async Task RunHostedServicesAsync(EngineHost host, Func<Task<bool>> isDone)
    {
        var workers = host.Services.GetServices<IHostedService>().ToArray();
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        foreach (var worker in workers)
            await worker.StartAsync(limit.Token);

        try
        {
            while (!await isDone())
                await Task.Delay(50, limit.Token);
        }
        finally
        {
            foreach (var worker in workers)
                await worker.StopAsync(CancellationToken.None);
        }
    }
}
