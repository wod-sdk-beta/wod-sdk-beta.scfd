using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace Scfd.Tests.Integration.Engine;

/// <summary>How a run ends when some or all of its details cannot be read, whatever also ended it.</summary>
public sealed class CaptureRunOutcomeTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";
    private const string First = "https://mstar.uz/events/1";
    private const string Second = "https://mstar.uz/events/2";

    [Fact]
    public async Task Capture_ShouldFail_WhenItReadItsListingAndNoDetail()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        var pipeline = (await host.RegisterAsync(schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }])).PipelineId;
        host.Fetcher.Set(Entry, Listing(First, Second), "application/xml");
        Unreadable(host, First);
        Unreadable(host, Second);

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        run.Status.Should().Be(RunStatus.Failed);
        run.CompletionReasonType.Should().Be(RunReasonType.DetailFailures);
        var overview = await OverviewAsync(host, pipeline);
        overview.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeNull();
    }

    [Fact]
    public async Task Capture_ShouldFail_WhenItReachesThePageLimitOfOlxAndReadsNoAd()
    {
        await using var host = await EngineHost.StartAsync(services =>
        {
            services.AddScfdContentSources();
            services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(ContentSourceKeys.SourceKey("www.olx.uz"));
        });
        var limits = OlxPipelinePlan.Declaration.Targets[0].Limits;
        var pipeline = (await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = OlxSourceAdapter.ApartmentRentCatalog },
            limits: limits, schedules: [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }])).PipelineId;
        string[] ads = [.. Enumerable.Range(0, 52).Select(ad => $"https://www.olx.uz/d/obyavlenie/kvartira-IDa{ad:000}c.html")];
        host.Fetcher.Set(OlxSourceAdapter.ApartmentRentCatalog, "<html lang='ru'><div data-testid='listing-grid'>"
            + string.Concat(ads.Select(ad => $"<a href='{new Uri(ad).AbsolutePath}'>Ad</a>")) + "</div></html>");
        foreach (var ad in ads)
            Unreadable(host, ad);

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        // The results page is one of the pages the limit counts.
        (run.Status, run.CompletionReasonType, run.Failed).Should().Be((RunStatus.Failed, (RunReasonType?)RunReasonType.PageLimit, limits.MaxPages!.Value - 1));
        var overview = await OverviewAsync(host, pipeline);
        overview.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeNull();
    }

    [Theory]
    [InlineData(false, RunStatus.Failed)]
    [InlineData(true, RunStatus.Partial)]
    public async Task Capture_ShouldFailOnlyWithoutASavedItem_WhenItsRequestsRunOut(bool isFirstRead, RunStatus status)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(limits: new() { MaxRequests = 3 })).PipelineId;
        string[] details = [First, Second, "https://mstar.uz/events/3"];
        host.Fetcher.Set(Entry, Listing(details), "application/xml");
        int asked = 0;
        foreach (var detail in details)
            host.Fetcher.Set(detail, (_, _) => Task.FromResult(asked++ == 0 && isFirstRead ? host.Fetcher.Response(detail, Event(1)) : NotReadable));

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        (run.Status, run.CompletionReasonType).Should().Be((status, (RunReasonType?)RunReasonType.RequestLimit));
    }

    [Fact]
    public async Task Capture_ShouldKeepItsRequestBudget_WhenItsReaderThrowsOnEachDetail()
    {
        const int budget = 4;
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ICaptureReader, ThrowingReader>());
        var pipeline = (await host.RegisterAsync(limits: new() { MaxRequests = budget })).PipelineId;
        string[] details = [.. Enumerable.Range(1, 9).Select(index => $"https://mstar.uz/events/{index}")];
        host.Fetcher.Set(Entry, Listing(details), "application/xml");
        foreach (var detail in details)
            host.Fetcher.Set(detail, "{}", ThrowingReader.ContentType);

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        host.Fetcher.Calls.Should().HaveCount(budget, "a page that was asked for is paid for, whatever its reader does");
        (run.Requests, run.CompletionReasonType, run.Failed).Should().Be((budget, (RunReasonType?)RunReasonType.RequestLimit, budget - 1));
        (await host.ScalarAsync<long>("SELECT sum(units)::bigint FROM scfd.resource_usage WHERE resource='requests'")).Should().Be(budget);
    }

    [Theory]
    [InlineData(WorkType.Capture)]
    [InlineData(WorkType.PostFollowUpCapture)]
    public async Task Capture_ShouldEndPartial_WhenItSavedOneDetailAndLostTheOther(WorkType type)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First, Second), "application/xml");
        Unreadable(host, First);
        host.Fetcher.Set(Second, Event(2));
        if (type == WorkType.PostFollowUpCapture)
            await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        (await RunAsync(host, pipeline, type)).Status.Should().Be(RunStatus.Partial);
    }

    private static string Listing(params string[] details)
    {
        return "<urlset>" + string.Concat(details.Select(detail => $"<url><loc>{detail}</loc></url>")) + "</urlset>";
    }

    private static string Event(int index)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
            """;
    }

    private static FetchResponse NotReadable => new() { OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = new() { Requests = 1 } };

    private static void Unreadable(EngineHost host, string url)
    {
        host.Fetcher.Set(url, (_, _) => Task.FromResult(NotReadable));
    }

    private static async Task<ContentSourceOverviewModel> OverviewAsync(EngineHost host, Guid pipeline)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>().GetAllOverviewsAsync())
            .Single(source => source.Sections.Any(section => section.PipelineId == pipeline));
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

    /// <summary>A reader that meets a value of another JSON type than its site always sent.</summary>
    private sealed class ThrowingReader : ICaptureReader
    {
        internal const string ContentType = "application/x-fixture";

        public string Key => "throwing";

        public bool CanRead(FetchedDocument document)
        {
            return document.ContentType == ContentType;
        }

        public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("The element is a number.");
        }
    }
}
