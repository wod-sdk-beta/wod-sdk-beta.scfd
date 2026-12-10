using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Exercises durable discovery identity, detail state and section membership through staged runs.</summary>
public sealed class PostgresDiscoveryRepositoryTests
{
    private const string Host = "discovery.example.test";
    private const string Catalog = "https://" + Host + "/sitemap.xml";
    private const string Detail = "https://" + Host + "/events/1";

    [Fact]
    public async Task DiscoveryStore_ShouldAdvanceRevisionOnAChangedObservationOfTheSameExternalKey()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var id = await host.ScalarAsync<Guid>("SELECT id FROM scfd.discoveries");
        var externalKey = await host.ScalarAsync<string>("SELECT external_key FROM scfd.discoveries");

        (await host.ScalarAsync<long>("SELECT revision FROM scfd.discoveries WHERE id=@id", ("id", id))).Should().Be(1);

        PublishCatalog(host, "2026-10-26T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT external_key FROM scfd.discoveries WHERE id=@id", ("id", id)))
            .Should().Be(externalKey);
        (await host.ScalarAsync<long>("SELECT revision FROM scfd.discoveries WHERE id=@id", ("id", id))).Should().Be(2);
    }

    [Fact]
    public async Task DiscoveryStore_ShouldMarkTheDiscoveryGoneWhenTheDetailIsGone()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var id = await host.ScalarAsync<Guid>("SELECT id FROM scfd.discoveries");

        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE id=@id", ("id", id)))
            .Should().Be("pending");
        host.Fetcher.Set(Detail, string.Empty, status: 410);

        await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture);

        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE id=@id", ("id", id)))
            .Should().Be("gone");
        host.Fetcher.Calls.Should().Equal(Catalog, Detail);
    }

    [Fact]
    public async Task DiscoveryStore_ShouldBackOffAFailingDetailAndParkItAtTheEighthFailure()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var id = await host.ScalarAsync<Guid>("SELECT id FROM scfd.discoveries");
        host.Fetcher.Set(Detail, (_, _) => Task.FromResult(TimedOut()));

        for (int attempt = 1; attempt < PostgresDiscoveryRepository.DetailAttemptLimit; attempt++)
        {
            await FollowUpAsync(host, registration.PipelineId);
            var wait = PostgresDiscoveryRepository.DetailRetryAfter(attempt);

            (await AttemptsAsync(host, id)).Should().Be(attempt);
            (await host.ScalarAsync<DateTimeOffset>("SELECT next_detail_at FROM scfd.discoveries WHERE id=@id", ("id", id)))
                .Should().Be(host.Clock.GetUtcNow() + wait, "failure {0} waits {1}", attempt, wait);
            host.Clock.Advance(wait - TimeSpan.FromSeconds(1));
            await StartFollowUpAsync(host, registration.PipelineId);
            (await host.DrainAsync()).Should().Be(0, "the discovery is not due before its backoff ends");
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }
        await FollowUpAsync(host, registration.PipelineId);

        (await AttemptsAsync(host, id)).Should().Be(PostgresDiscoveryRepository.DetailAttemptLimit);
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE id=@id", ("id", id))).Should().Be("failed");
        (await host.ScalarAsync<bool>("SELECT next_detail_at='infinity' FROM scfd.discoveries WHERE id=@id", ("id", id))).Should().BeTrue();
        host.Fetcher.Calls.Count(url => url == Detail).Should().Be(PostgresDiscoveryRepository.DetailAttemptLimit);

        host.Clock.Advance(TimeSpan.FromDays(30));
        await StartFollowUpAsync(host, registration.PipelineId);

        (await host.DrainAsync()).Should().Be(0, "no seed selects a parked discovery");
        host.Fetcher.Calls.Count(url => url == Detail).Should().Be(PostgresDiscoveryRepository.DetailAttemptLimit);
        using var scope = host.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        (await stages.DiscoveriesAsync(registration.PipelineId, "failed", 0, 10, CancellationToken.None))
            .Should().ContainSingle(row => row.Id == id && row.Status == DiscoveryStatus.Failed,
                "the console still lists a parked discovery");
        (await stages.DiscoveriesAsync(registration.PipelineId, null, 0, 10, CancellationToken.None)).Should().ContainSingle();
    }

    [Fact]
    public async Task DiscoveryStore_ShouldResetTheAttemptsWhenTheDetailIsCaptured()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var id = await host.ScalarAsync<Guid>("SELECT id FROM scfd.discoveries");
        host.Fetcher.Set(Detail, (_, _) => Task.FromResult(TimedOut()));

        await FollowUpAsync(host, registration.PipelineId);
        host.Clock.Advance(PostgresDiscoveryRepository.DetailRetryAfter(1));
        await FollowUpAsync(host, registration.PipelineId);

        (await AttemptsAsync(host, id)).Should().Be(2);

        host.Fetcher.Set(Detail, EventPage);
        host.Clock.Advance(PostgresDiscoveryRepository.DetailRetryAfter(2));
        await FollowUpAsync(host, registration.PipelineId);

        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE id=@id", ("id", id))).Should().Be("captured");
        (await AttemptsAsync(host, id)).Should().Be(0);
    }

    [Fact]
    public async Task DiscoveryStore_ShouldQueueAParkedDiscoveryAgainOnlyWhenItsListingChanges()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var id = await host.ScalarAsync<Guid>("SELECT id FROM scfd.discoveries");
        await host.ExecuteAsync("""
            UPDATE scfd.discoveries SET detail_state='failed',detail_attempts=@limit,next_detail_at='infinity' WHERE id=@id
            """, ("limit", PostgresDiscoveryRepository.DetailAttemptLimit), ("id", id));

        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await host.ScalarAsync<bool>("SELECT detail_state='failed' AND next_detail_at='infinity' FROM scfd.discoveries WHERE id=@id",
            ("id", id))).Should().BeTrue("an unchanged listing stays parked");

        PublishCatalog(host, "2026-10-26T09:00:00Z");
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE id=@id", ("id", id))).Should().Be("pending");
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_detail_at FROM scfd.discoveries WHERE id=@id", ("id", id)))
            .Should().Be(host.Clock.GetUtcNow(), "a changed listing is due at once");
        (await AttemptsAsync(host, id)).Should().Be(PostgresDiscoveryRepository.DetailAttemptLimit, "only a capture or a gone finding resets the count");

        host.Fetcher.Set(Detail, (_, _) => Task.FromResult(TimedOut()));
        await FollowUpAsync(host, registration.PipelineId);

        (await host.ScalarAsync<bool>("SELECT detail_state='failed' AND next_detail_at='infinity' FROM scfd.discoveries WHERE id=@id",
            ("id", id))).Should().BeTrue("one more failure parks it again");
        (await AttemptsAsync(host, id)).Should().Be(PostgresDiscoveryRepository.DetailAttemptLimit + 1);
    }

    [Fact]
    public async Task DiscoveryStore_ShouldShareOneDiscoveryAcrossTwoPipelineScopes()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var wholePostSource = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var section = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            
            PostSourceId = wholePostSource.PostSourceId,
            Scope = new() { Url = Catalog },
        }));

        section.Id.Should().NotBe(wholePostSource.Id);
        PublishCatalog(host, "2026-10-25T09:00:00Z");

        await RunAsync(host, wholePostSource.Id, WorkType.PostPreviewCapture);
        await RunAsync(host, section.Id, WorkType.PostPreviewCapture);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(1);

        var memberships = await host.ScalarAsync<Guid[]>("""
            SELECT array_agg(scope.pipeline_id)
            FROM scfd.discovery_scopes scope
            JOIN scfd.discoveries discovery ON discovery.id=scope.discovery_id
            WHERE discovery.url=@detail AND scope.catalog_url=@catalog
            """, ("detail", Detail), ("catalog", Catalog));

        memberships.Should().BeEquivalentTo(new[] { wholePostSource.Id, section.Id });
    }

    private static void PublishCatalog(EngineHost host, string lastModified) => host.Fetcher.Set(Catalog,
        $"<urlset><url><loc>{Detail}</loc><lastmod>{lastModified}</lastmod></url></urlset>", "application/xml");

    private static async Task RunAsync(EngineHost host, Guid pipelineId, WorkType kind)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(pipelineId, kind));

        (await host.DrainAsync()).Should().Be(1);
    }

    // Runs one Post FollowUp Capture at the clock's time, which fetches the one discovery.
    private static async Task FollowUpAsync(EngineHost host, Guid pipelineId)
    {
        await StartFollowUpAsync(host, pipelineId);

        (await host.DrainAsync()).Should().Be(1);
    }

    private static async Task StartFollowUpAsync(EngineHost host, Guid pipelineId)
    {
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipelineId, WorkType.PostFollowUpCapture));
    }

    private static Task<int> AttemptsAsync(EngineHost host, Guid id) =>
        host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries WHERE id=@id", ("id", id));

    private static FetchResponse TimedOut() => new()
    {
        OutcomeType = FetchOutcomeType.FetchTimeout, Message = "Fixture timeout.", ResourceUsage = new() { Requests = 1 },
    };

    private const string EventPage = """
        <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
        "name":"The fixture event","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
        """;
}
