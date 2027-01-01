using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;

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
    public async Task StoreListings_ShouldApplyEachSightingInThePagesOrder_WhenThePageNamesAListingTwice()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        var claim = (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        StepTarget[] page =
        [
            Sighting("twice", 1, "Two rooms", "2026-10-26T09:00:00Z"), Sighting("once", 2, "One room", null),
            Sighting("twice", 3, null, "2026-10-25T09:00:00Z"),
        ];
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        Task<PostgresDiscoveryRepository.StoredListings> StoreAsync()
        {
            return PostgresDiscoveryRepository.StoreListingsAsync(connection, transaction,
                claim.Frozen, claim.Item, page, host.Clock.GetUtcNow(), CancellationToken.None);
        }

        var first = await StoreAsync();
        var again = await StoreAsync();
        await transaction.CommitAsync();

        first.Ids.Should().HaveCount(3, "a page counts what it names").And.Subject.Distinct().Should().HaveCount(2);
        (first.HasNew, again.HasNew).Should().Be((true, false));
        again.Ids.Should().BeEquivalentTo(first.Ids);
        (await host.ScalarAsync<string>("""
            SELECT string_agg(concat_ws(' ',external_key,right(url,1),title,revision,to_char(source_modified_at AT TIME ZONE 'UTC','DD')),', ' ORDER BY external_key)
            FROM scfd.discoveries
            """)).Should().Be("once 2 One room 1, twice 3 Two rooms 4 26", "the later sighting's address stands, over what only the first one said");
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
            var wait = PostgresDiscoveryRepository.ToDetailRetryDelay(attempt);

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
        EngineHost.Data(await stages.DiscoveriesAsync(registration.PipelineId, "failed", null, 10, CancellationToken.None)).Data
            .Should().ContainSingle(row => row.Id == id && row.Status == DiscoveryStatus.Failed,
                "the console still lists a parked discovery");
        EngineHost.Data(await stages.DiscoveriesAsync(registration.PipelineId, null, null, 10, CancellationToken.None)).Data
            .Should().ContainSingle();
    }

    [Fact]
    public async Task Discoveries_ShouldReturnEveryRowOnce_WhileARunSeesRowsAgainAndFindsMore()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        var listed = Enumerable.Range(1, 5).Select(Listing).ToArray();
        // One catalog page's rows share their first sighting, so only the id orders them.
        PublishCatalog(host, "2026-10-25T09:00:00Z", listed);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        using var scope = host.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();

        async Task<CursorPage<PipelineDiscoveryModel>> PageAsync(string? cursor, int limit)
        {
            return EngineHost.Data(await stages.DiscoveriesAsync(registration.PipelineId, null, cursor, limit, CancellationToken.None));
        }

        var first = await PageAsync(null, 2);

        // The next run lists only the rows not read yet, and one new one.
        var unread = await host.ScalarAsync<string[]>("SELECT array_agg(url) FROM scfd.discoveries WHERE id<>ALL(@read)",
            ("read", first.Data.Select(row => row.Id).ToArray()));
        PublishCatalog(host, "2026-10-26T09:00:00Z", [.. unread, Listing(6)]);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        var read = first.Data.ToList();
        for (var page = first; page.HasMore;)
        {
            page = await PageAsync(page.Next, 2);
            read.AddRange(page.Data);
        }

        read.Select(row => row.Url).Should().BeEquivalentTo(listed, "every row there when paging started appears once");
        var whole = await PageAsync(null, 6);
        whole.Data[0].Url.Should().Be(Listing(6), "the newest found comes first");
        whole.HasMore.Should().BeFalse();
        (await PageAsync(whole.Next, 6)).Data.Should().BeEmpty();
        (await stages.DiscoveriesAsync(registration.PipelineId, null, "not-a-cursor", 2, CancellationToken.None))
            .Should().BeOfType<Result<CursorPage<PipelineDiscoveryModel>>.Failure>();
    }

    [Fact]
    public async Task Discoveries_ShouldPutAListingFirst_WhenTheSectionFindsItAfterAnotherSectionDid()
    {
        await using var host = await EngineHost.StartAsync();
        var first = await host.RegisterAsync(Host);
        using var scope = host.Services.CreateScope();
        var second = await DeclareSectionAsync(scope.ServiceProvider, first.PipelineId);
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();

        async Task<CursorPage<PipelineDiscoveryModel>> PageAsync(
            Guid pipeline,
            string? cursor,
            int limit)
        {
            return EngineHost.Data(
                await stages.DiscoveriesAsync(pipeline, null, cursor, limit, CancellationToken.None));
        }

        PublishCatalog(host, "2026-10-25T09:00:00Z", [Listing(1)]);
        await RunAsync(host, first.PipelineId, WorkType.PostPreviewCapture);
        host.Clock.Advance(TimeSpan.FromDays(30));
        // Two rows of the second section share one first sighting, so a page may end between them.
        PublishCatalog(host, "2026-10-25T09:00:00Z", [Listing(2), Listing(3)]);
        await RunAsync(host, second.Id, WorkType.PostPreviewCapture);
        host.Clock.Advance(TimeSpan.FromDays(30));

        PublishCatalog(host, "2026-10-25T09:00:00Z", [Listing(1), Listing(2), Listing(3)]);
        await RunAsync(host, second.Id, WorkType.PostPreviewCapture);

        var page = await PageAsync(second.Id, null, 1);
        page.Data.Single().Url.Should().Be(Listing(1), "this section found it last, whenever the source first listed it");
        var read = page.Data.ToList();
        while (page.HasMore)
        {
            page = await PageAsync(second.Id, page.Next, 1);
            read.AddRange(page.Data);
        }

        read.Select(row => row.Url).Should().HaveCount(3).And.BeEquivalentTo([Listing(1), Listing(2), Listing(3)], "a tie neither repeats nor skips a row");
        // A later sighting moves nothing.
        host.Clock.Advance(TimeSpan.FromDays(1));
        PublishCatalog(host, "2026-10-25T09:00:00Z", [Listing(2)]);
        await RunAsync(host, second.Id, WorkType.PostPreviewCapture);
        (await PageAsync(second.Id, null, 3)).Data.Select(row => row.Id).Should().Equal(read.Select(row => row.Id));
    }

    [Fact]
    public async Task Discoveries_ShouldRefuseTheCursorOfAnotherSection()
    {
        await using var host = await EngineHost.StartAsync();
        var first = await host.RegisterAsync(Host);
        using var scope = host.Services.CreateScope();
        var second = await DeclareSectionAsync(scope.ServiceProvider, first.PipelineId);
        PublishCatalog(host, "2026-10-25T09:00:00Z", [Listing(1), Listing(2)]);
        await RunAsync(host, first.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, second.Id, WorkType.PostPreviewCapture);
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        string cursor = EngineHost.Data(await stages.DiscoveriesAsync(first.PipelineId, null, null, 1, CancellationToken.None)).Next;

        EngineHost.Data(await stages.DiscoveriesAsync(first.PipelineId, null, cursor, 1, CancellationToken.None)).Data.Should().ContainSingle();
        (await stages.DiscoveriesAsync(second.Id, null, cursor, 1, CancellationToken.None))
            .Should().BeOfType<Result<CursorPage<PipelineDiscoveryModel>>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Validation);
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
        host.Clock.Advance(PostgresDiscoveryRepository.ToDetailRetryDelay(1));
        await FollowUpAsync(host, registration.PipelineId);

        (await AttemptsAsync(host, id)).Should().Be(2);

        host.Fetcher.Set(Detail, EventPage);
        host.Clock.Advance(PostgresDiscoveryRepository.ToDetailRetryDelay(2));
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
        var section = await DeclareSectionAsync(scope.ServiceProvider, registration.PipelineId);

        section.Id.Should().NotBe(registration.PipelineId);
        PublishCatalog(host, "2026-10-25T09:00:00Z");

        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, section.Id, WorkType.PostPreviewCapture);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(1);

        var memberships = await host.ScalarAsync<Guid[]>("""
            SELECT array_agg(scope.pipeline_id)
            FROM scfd.discovery_scopes scope
            JOIN scfd.discoveries discovery ON discovery.id=scope.discovery_id
            WHERE discovery.url=@detail AND scope.catalog_url=@catalog
            """, ("detail", Detail), ("catalog", Catalog));

        memberships.Should().BeEquivalentTo(new[] { registration.PipelineId, section.Id });
    }

    [Fact]
    public async Task FollowUp_ShouldReadAListingOnce_WhenAnotherSectionTakesItFromAPausedRun()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var whole = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var section = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = whole.ContentSourceId, Scope = new() { Url = Catalog },
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
        }));
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        host.Fetcher.Set(Detail, EventPage);
        await RunAsync(host, whole.Id, WorkType.PostPreviewCapture);
        await RunAsync(host, section.Id, WorkType.PostPreviewCapture);
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var held = EngineHost.Data(await runs.StartAsync(whole.Id, WorkType.PostFollowUpCapture));
        EngineHost.Data(await runs.SetPausedAsync(whole.Id, true));

        // The scheduler first asks whether the section has a listing due, then queues it.
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync()).Should().Be(1, "nobody works a paused pipeline's run");
        (await host.DrainAsync()).Should().Be(1);
        EngineHost.Data(await runs.SetPausedAsync(whole.Id, false));
        await host.DrainAsync();

        host.Fetcher.Calls.Count(url => url == Detail).Should().Be(1, "the section read it while the run was paused");
        var run = EngineHost.Data(await runs.GetAsync(held.Id));
        (run.Status, run.Failed, run.Captured).Should().Be((RunStatus.Completed, 0, 0));
        (await host.ScalarAsync<string>("SELECT a.outcome||' '||a.message FROM scfd.step_attempts a WHERE a.run_id=@run", ("run", held.Id)))
            .Should().Be("ok Another run took this listing over; nothing was requested.");
    }

    [Fact]
    public async Task FollowUp_ShouldReadAListingOnce_WhenItsPipelineIsPausedWhileAWorkerReadsIt()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Host);
        using var scope = host.Services.CreateScope();
        var section = await DeclareSectionAsync(scope.ServiceProvider, registration.PipelineId);
        PublishCatalog(host, "2026-10-25T09:00:00Z");
        host.Fetcher.Set(Detail, EventPage);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, section.Id, WorkType.PostPreviewCapture);
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var held = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));
        var reading = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, true));

        var other = EngineHost.Data(await runs.StartAsync(section.Id, WorkType.PostFollowUpCapture));
        await engine.ExecuteAsync(reading!, CancellationToken.None);
        await host.DrainAsync();

        host.Fetcher.Calls.Count(url => url == Detail).Should().Be(1, "the worker still reads it for the paused pipeline");
        other.CompletionReasonType.Should().Be(RunReasonType.NoItems);
        EngineHost.Data(await runs.GetAsync(held.Id)).Captured.Should().Be(1);

        // A worker that died reads nothing: once its lease ran out, another section may take the listing.
        PublishCatalog(host, "2026-10-26T09:00:00Z");
        await RunAsync(host, section.Id, WorkType.PostPreviewCapture);
        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, false));
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull();
        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, true));
        await RunAsync(host, section.Id, WorkType.PostFollowUpCapture);

        host.Fetcher.Calls.Count(url => url == Detail).Should().Be(2);
    }

    /// <summary>Declares a second section, the catalog page's own, on a pipeline's source.</summary>
    private static async Task<PipelineModel> DeclareSectionAsync(IServiceProvider services, Guid pipelineId)
    {
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var whole = EngineHost.Data(await registry.GetPipelineAsync(pipelineId));

        return EngineHost.Data(await registry.DeclarePipelineAsync(new() { ContentSourceId = whole.ContentSourceId, Scope = new() { Url = Catalog } }));
    }

    private static void PublishCatalog(EngineHost host, string lastModified)
    {
        PublishCatalog(host, lastModified, [Detail]);
    }

    private static void PublishCatalog(
        EngineHost host,
        string lastModified,
        IReadOnlyList<string> listings)
    {
        host.Fetcher.Set(Catalog,
            $"<urlset>{string.Concat(listings.Select(url => $"<url><loc>{url}</loc><lastmod>{lastModified}</lastmod></url>"))}</urlset>",
            "application/xml");
    }

    private static string Listing(int number)
    {
        return $"https://{Host}/events/{number}";
    }

    private static StepTarget Sighting(
        string key,
        int number,
        string? title,
        string? lastModified)
    {
        return new()
        {
            StepKey = "detail", Target = Listing(number),
            Discovery = new()
            {
                Url = Listing(number), ExternalKey = key, Title = title,
                LastModifiedUtc = lastModified is null ? null : DateTimeOffset.Parse(lastModified, CultureInfo.InvariantCulture),
            },
        };
    }

    private static async Task RunAsync(
        EngineHost host,
        Guid pipelineId,
        WorkType kind)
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

    private static Task<int> AttemptsAsync(EngineHost host, Guid id)
    {
        return host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries WHERE id=@id", ("id", id));
    }

    private static FetchResponse TimedOut()
    {
        return new()
        {
            OutcomeType = FetchOutcomeType.FetchTimeout, Message = "Fixture timeout.", ResourceUsage = new() { Requests = 1 },
        };
    }

    private const string EventPage = """
        <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
        "name":"The fixture event","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
        """;
}
