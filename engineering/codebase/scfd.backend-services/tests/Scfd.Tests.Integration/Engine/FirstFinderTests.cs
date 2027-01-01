using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Which of two pipelines that listed an ad counts as the one that found its post first.</summary>
public sealed class FirstFinderTests
{
    private const string Host = "finder.example.test";
    private const string Catalog = "https://" + Host + "/sitemap.xml";
    private const string Ad = "https://" + Host + "/events/1";

    [Fact]
    public async Task FollowUp_ShouldKeepTheCapturingPipelineFirst_WhenAnotherListedTheAdBefore()
    {
        await using var host = await EngineHost.StartAsync();
        var lister = (await host.RegisterAsync(Host)).PipelineId;
        var reader = (await host.RegisterAsync(Host, pipelineScope: new PipelineScope { Url = Catalog })).PipelineId;
        host.Fetcher.Set(Catalog, $"<urlset><url><loc>{Ad}</loc></url></urlset>", "application/xml");
        host.Fetcher.Set(Ad, """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
        await RunAsync(host, lister, WorkType.PostPreviewCapture);
        await RunAsync(host, reader, WorkType.PostPreviewCapture);
        // Time passes between two writes of one completion, as it does outside a test.
        host.Clock.AutoAdvanceAmount = TimeSpan.FromMilliseconds(1);

        await RunAsync(host, reader, WorkType.PostFollowUpCapture);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(2, "both pipelines found the ad");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        (await PostgresContentSourceOverviewReadRepository.ReadSectionPostCountsAsync(
                connection, CancellationToken.None))
            .Should().Equal(new Dictionary<Guid, int> { [reader] = 1 });
    }

    private static async Task RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType type)
    {
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, type));
        await host.DrainAsync();
    }
}
