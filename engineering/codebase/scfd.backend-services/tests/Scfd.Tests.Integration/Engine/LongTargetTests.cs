using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What a run does with an address or a key too long for the store's unique indexes.</summary>
public sealed class LongTargetTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";
    private const string First = "https://mstar.uz/events/1";

    [Fact]
    public async Task Capture_ShouldSkipALongAddress_AndSaveTheAdBesideIt()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing("https://mstar.uz/events/" + Tail(6000), First), "application/xml");
        host.Fetcher.Set(First, Event("#event"));

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        run.Status.Should().Be(RunStatus.Completed);
        (run.Discovered, run.Captured, run.Failed).Should().Be((1, 1, 0));
        host.Fetcher.Calls.Should().Equal(Entry, First);
    }

    [Fact]
    public async Task Capture_ShouldTakeAnAddressAtTheLimit_AndSkipTheNextByte()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        const string root = "https://mstar.uz/events/";
        string longest = root + Tail(RunPlanner.MaxAddressLength - root.Length);
        host.Fetcher.Set(Entry, Listing(longest, longest + "a"), "application/xml");
        host.Fetcher.Set(longest, Event("#event"));

        (await RunAsync(host, pipeline, WorkType.Capture)).Captured.Should().Be(1);

        host.Fetcher.Calls.Should().Equal(Entry, longest);
    }

    [Fact]
    public async Task Preview_ShouldNotStoreALongListing()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing("https://mstar.uz/events/" + Tail(3000), First), "application/xml");

        var run = await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        run.Status.Should().Be(RunStatus.Completed);
        run.Discovered.Should().Be(1);
        (await host.ScalarAsync<string[]>("SELECT array_agg(url) FROM scfd.discoveries")).Should().Equal([First], "a listing no run can queue would stay due for ever");
        (await host.ScalarAsync<string>("SELECT (o->'result'->>'input')||' '||(o->'result'->>'output') FROM scfd.step_attempts,jsonb_array_elements(operations) o WHERE o->>'key'='save-discoveries'"))
            .Should().Be("2 1", "the skipped target shows as input without output");
    }

    [Fact]
    public async Task Preview_ShouldLeaveOutALongPage_AndStartAtTheEntryPageAgain()
    {
        const string page = "https://mstar.uz/sitemap-1.xml";
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, $"<sitemapindex><sitemap><loc>https://mstar.uz/{Tail(3000)}.xml</loc></sitemap><sitemap><loc>{page}</loc></sitemap></sitemapindex>",
            "application/xml");
        host.Fetcher.Set(page, Listing(First), "application/xml");
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        host.Clock.Advance(TimeSpan.FromHours(1));

        (await RunAsync(host, pipeline, WorkType.PostPreviewCapture)).Status.Should().Be(RunStatus.Completed);

        host.Fetcher.Calls.Should().Equal(Entry, page, Entry, page);
    }

    [Fact]
    public async Task Capture_ShouldFailItsItemOnce_WhenThePagesKeyIsTooLong()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        host.Fetcher.Set(First, Event("#" + Tail(6000)));

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        run.Failed.Should().Be(1);
        run.Message!.Should().Contain("The key is too long for its index: keep it within 2600 bytes");
        host.Fetcher.Calls.Count(url => url == First).Should().Be(1, "the same key is refused again");
    }

    /// <summary>Builds text that does not compress, as PostgreSQL would fit a repeated one into an index row.</summary>
    private static string Tail(int length)
    {
        var random = new Random(7);

        return string.Concat(Enumerable.Range(0, length).Select(_ => "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"[random.Next(62)]));
    }

    private static string Listing(params string[] urls)
    {
        return "<urlset>" + string.Concat(urls.Select(url => $"<url><loc>{url}</loc></url>")) + "</urlset>";
    }

    private static string Event(string key)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"{{key}}",
            "name":"The fixture","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """;
    }

    private static async Task<RunModel> RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType type)
    {
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, type));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }
}
