using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Two pipelines read one source: each delivers what its own pages list, though the other captured it.</summary>
public sealed class LinkSightingTests
{
    private const string Host = "sighting.example.test";
    private const string Catalog = "https://" + Host + "/sitemap.xml";

    [Fact]
    public async Task Preview_ShouldDeliverAKnownPostOnce_ToThePipelineThatListsIt()
    {
        await using var host = await EngineHost.StartAsync();
        var (first, second) = await TwoAsync(host);
        Publish(host, 1);
        await RunAsync(host, first.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, first.PipelineId, WorkType.PostFollowUpCapture);

        (await PulledAsync(host, second.SubscriptionId, 0)).Should().BeEmpty("only the first pipeline has read the source");

        await RunAsync(host, second.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, second.PipelineId, WorkType.PostPreviewCapture);

        (await PulledAsync(host, second.SubscriptionId, 1)).Should().Equal(DeliveryEventType.PostNew);
        (await PulledAsync(host, first.SubscriptionId, 1)).Should().Equal(DeliveryEventType.PostNew);
        host.Fetcher.Calls.Count(url => url == Detail(1)).Should().Be(1, "the second pipeline reads no page the store already holds");
    }

    [Fact]
    public async Task FollowUp_ShouldDeliverToEveryPipelineThatListedThePost()
    {
        await using var host = await EngineHost.StartAsync();
        var (first, second) = await TwoAsync(host);
        Publish(host, 1);
        await RunAsync(host, first.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, second.PipelineId, WorkType.PostPreviewCapture);

        await RunAsync(host, first.PipelineId, WorkType.PostFollowUpCapture);

        (await PulledAsync(host, first.SubscriptionId, 1)).Should().Equal(DeliveryEventType.PostNew);
        (await PulledAsync(host, second.SubscriptionId, 1)).Should().Equal(DeliveryEventType.PostNew);
    }

    [Fact]
    public async Task FollowUp_ShouldDeliverTheFinalVerdictLast_WhenAnotherPipelinesListingTurnsIt()
    {
        await using var host = await EngineHost.StartAsync();
        var (first, second) = await TwoAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var selector = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new()
        {
            TenantId = first.TenantId, Name = "only-first",
            Selector = new() { ContentSources = new() { Include = [new() { PipelineId = first.PipelineId }], Exclude = [new() { PipelineId = second.PipelineId }] } },
        }));
        Publish(host, 1);
        await RunAsync(host, first.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, second.PipelineId, WorkType.PostPreviewCapture);

        await RunAsync(host, first.PipelineId, WorkType.PostFollowUpCapture);

        (await PulledAsync(host, selector.Id, 2)).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched);
    }

    [Fact]
    public async Task Capture_ShouldDeliverAKnownPost_WhenTheRunsLimitLeavesItsPageUnread()
    {
        await using var host = await EngineHost.StartAsync();
        var (first, second) = await TwoAsync(host, new PipelineLimits { MaxItems = 1, MaxPages = 1 });
        Publish(host, 1, 2, 3);
        await RunAsync(host, first.PipelineId, WorkType.Capture);
        int read = host.Fetcher.Calls.Count;

        await RunAsync(host, second.PipelineId, WorkType.Capture);

        (host.Fetcher.Calls.Count - read).Should().BeLessThan(4, "the limit leaves known pages unread");
        (await PulledAsync(host, second.SubscriptionId, 3)).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostNew, DeliveryEventType.PostNew);
        (await PulledAsync(host, first.SubscriptionId, 3)).Should().HaveCount(3);
    }

    private static async Task<(
        (Guid TenantId, Guid PipelineId, Guid SubscriptionId) First,
        (Guid TenantId, Guid PipelineId, Guid SubscriptionId) Second
    )> TwoAsync(
        EngineHost host,
        PipelineLimits? limits = null)
    {
        var first = await host.RegisterAsync(Host);
        var second = await host.RegisterAsync(Host, pipelineScope: new PipelineScope { Url = Catalog }, limits: limits);
        second.PipelineId.Should().NotBe(first.PipelineId);

        return (first, second);
    }

    private static string Detail(int number)
    {
        return $"https://{Host}/events/{number}";
    }

    private static void Publish(EngineHost host, params int[] numbers)
    {
        host.Fetcher.Set(Catalog, $"<urlset>{string.Concat(numbers.Select(number => $"<url><loc>{Detail(number)}</loc></url>"))}</urlset>", "application/xml");
        foreach (int number in numbers)
            host.Fetcher.Set(Detail(number), $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event{{number}}",
                "name":"The fixture event {{number}}","description":"Event number {{number}} with music.","startDate":"2026-11-0{{number}}T19:00:00+05:00"}</script></html>
                """);
    }

    private static async Task RunAsync(
        EngineHost host,
        Guid pipelineId,
        WorkType type)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await using var scope = host.Services.CreateAsyncScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipelineId, type));
        (await host.DrainAsync()).Should().BePositive();
    }

    /// <summary>Reads a subscription's event types once at least <paramref name="expected"/> are visible.</summary>
    /// <remarks>An open transaction of any test's database on the server keeps later events back.</remarks>
    private static async Task<IReadOnlyList<DeliveryEventType>> PulledAsync(
        EngineHost host,
        Guid subscriptionId,
        int expected)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = EngineHost.Data(await delivery.PullAsync(subscriptionId));

            if (page.Data.Count >= expected || elapsed.Elapsed > TimeSpan.FromSeconds(30)) return [.. page.Data.Select(item => item.Type)];

            await Task.Delay(50);
        }
    }
}
