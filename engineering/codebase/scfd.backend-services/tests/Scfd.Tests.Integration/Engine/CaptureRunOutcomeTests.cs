using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>How a run that captures ends when some or all of its details cannot be read.</summary>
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
        host.Fetcher.Set(Entry, Listing(), "application/xml");
        Unreadable(host, First);
        Unreadable(host, Second);

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        run.Status.Should().Be(RunStatus.Failed);
        run.CompletionReasonType.Should().Be(RunReasonType.DetailFailures);
        using var scope = host.Services.CreateScope();
        var overview = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>().ListOverviewAsync())
            .Single(source => source.Sections.Any(section => section.PipelineId == pipeline));
        overview.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeNull();
    }

    [Theory]
    [InlineData(WorkType.Capture)]
    [InlineData(WorkType.PostFollowUpCapture)]
    public async Task Capture_ShouldEndPartial_WhenItSavedOneDetailAndLostTheOther(WorkType type)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(), "application/xml");
        Unreadable(host, First);
        host.Fetcher.Set(Second, """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture 2","description":"An event with music.","startDate":"2026-11-02T19:00:00+05:00"}</script></html>
            """);
        if (type == WorkType.PostFollowUpCapture)
            await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        (await RunAsync(host, pipeline, type)).Status.Should().Be(RunStatus.Partial);
    }

    private static string Listing() => $"<urlset><url><loc>{First}</loc></url><url><loc>{Second}</loc></url></urlset>";

    private static void Unreadable(EngineHost host, string url) => host.Fetcher.Set(url, (_, _) => Task.FromResult(
        new FetchResponse { OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = new() { Requests = 1 } }));

    private static async Task<RunModel> RunAsync(EngineHost host, Guid pipeline, WorkType type)
    {
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, type));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }
}
