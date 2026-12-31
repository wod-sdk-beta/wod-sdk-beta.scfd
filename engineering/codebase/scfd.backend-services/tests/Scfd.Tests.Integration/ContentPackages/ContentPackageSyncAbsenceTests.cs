using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.Engine;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>A registry the host does not load stays as stored but cannot run, until its return reuses its ids.</summary>
public sealed class ContentPackageSyncAbsenceTests
{
    private const string CatalogKey = "test.absent";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    private readonly EngineHost.FixtureFetcher _fetcher;

    /// <summary>Creates the fetcher every start of a test shares.</summary>
    public ContentPackageSyncAbsenceTests() => _fetcher = new(_clock);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sync_ShouldLeaveEveryRowOfTheAbsentRegistryUntouched_AndReuseItsIdsAndSettingsWhenItReturns(bool olxIsAbsent)
    {
        var (absentPublisher, absentSource, presentSource) = olxIsAbsent
            ? (OlxConstants.OrganizationKey, OlxConstants.SourceKey, AfishaContentPackage.SourceKey)
            : (AfishaContentPackage.OrganizationKey, AfishaContentPackage.SourceKey, OlxConstants.SourceKey);
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        ContentPackageSyncSummary first;
        SyncHost both;
        await using (both = await StartAsync(connectionString, olx: true, afisha: true))
        {
            first = await both.SyncedAsync();
            await SetOperatorStateAsync(both, connectionString, absentSource);
            await StoreHistoryAsync(both, connectionString, absentSource);
        }

        var absentBefore = await ContentStoreProbe.RowVersionsOwnedByAsync(connectionString, absentPublisher, absentSource, CatalogKey);
        absentBefore.Should().Contain(row => row.StartsWith("content_source_settings|") && row.Contains("\"manual\""), "the operator's setting is stored");
        absentBefore.Should().Contain(row => row.StartsWith("catalog_sources|"), "the operator's switch is stored");
        var everythingBefore = await ContentStoreProbe.SchemaRowVersionsAsync(connectionString);
        everythingBefore.Select(row => row.Split("|")[0]).Distinct().Should()
            .Contain(["posts", "runs", "work_item", "subscriptions", "subscription_event", "schedules", "source_assets"], "the source has a history");
        everythingBefore.Should().ContainSingle(row => row.StartsWith("schedules|") && row.Contains("\"turned_off_at\":\"2026"), "an operator turned one off");
        var absentId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", absentSource));
        var presentId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", presentSource));

        foreach (var (isPresentLoaded, reason) in new[] { (true, "one package is loaded"), (false, "no package is loaded") })
        {
            Guid[] loaded = isPresentLoaded ? [presentId] : [];
            _clock.Advance(TimeSpan.FromHours(1));
            await using var host = await StartAsync(connectionString, isPresentLoaded && !olxIsAbsent, isPresentLoaded && olxIsAbsent, both.Parts.Files);

            var summary = await host.SyncedAsync();

            summary.Should().BeEquivalentTo(new ContentPackageSyncSummary { AcceptedContentSourceIds = loaded }, reason);
            host.Eligible.Ids.Should().BeEquivalentTo(loaded, "the absent source cannot run on this host");
            (await ContentStoreProbe.SchemaRowVersionsAsync(connectionString)).Should().Equal(everythingBefore, reason);

            await using var scope = host.Services.CreateAsyncScope();
            var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
            (await engine.QueueDueAsync()).Should().Be(0, "the due schedule's source is away");
            (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().BeNull("the queued run's source is away");
            (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None)).Should().BeNull();
            (await engine.ProcessNextAsync()).Should().BeFalse();
            await Assets(host).QueueMissingAsync([], host.Eligible.Ids, CancellationToken.None);
            (await Assets(host).ClaimAsync([], host.Eligible.Ids, CancellationToken.None)).Should().BeNull("the due copy's source is away");
            _fetcher.Calls.Should().BeEmpty();
            (await ContentStoreProbe.SchemaRowVersionsAsync(connectionString)).Should().Equal(everythingBefore, "no worker found work: " + reason);
        }

        _clock.Advance(TimeSpan.FromHours(1));
        await using var returned = await StartAsync(connectionString, olx: true, afisha: true, both.Parts.Files);
        var back = await returned.SyncedAsync();

        back.Should().BeEquivalentTo(new ContentPackageSyncSummary { AcceptedContentSourceIds = first.AcceptedContentSourceIds });
        back.AcceptedContentSourceIds.Should().Contain(absentId);
        returned.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds, "the returned source can run again under the same id");
        (await ContentStoreProbe.RowVersionsOwnedByAsync(connectionString, absentPublisher, absentSource, CatalogKey)).Should().Equal(absentBefore);
        (await ContentStoreProbe.SchemaRowVersionsAsync(connectionString)).Should().Equal(everythingBefore);
        await ShouldFindWorkAsync(returned, connectionString, absentId);
    }

    /// <summary>Starts a host whose loaded packages bring their adapter and plan, as a source's registration does.</summary>
    private Task<SyncHost> StartAsync(
        string connectionString,
        bool olx,
        bool afisha,
        InMemoryFiles? files = null) =>
        SyncHost.StartAsync(connectionString, olx, afisha, _clock, files, services =>
        {
            EngineHost.AddOfflineEngine(services, _fetcher);
            if (olx)
                services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(new ContentSourceKey(OlxConstants.SourceKey)).AddSingleton(OlxPipelinePlan.Declaration);
            if (afisha)
                services.AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>(new ContentSourceKey(AfishaContentPackage.SourceKey)).AddSingleton(AfishaPipelinePlan.Declaration);
        });

    /// <summary>Checks that the work the absent source kept is found once its package is back.</summary>
    private static async Task ShouldFindWorkAsync(
        SyncHost host,
        string connectionString,
        Guid sourceId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        long images = await CountImagesAsync();

        (await engine.QueueDueAsync()).Should().Be(1, "the due schedule kept its slot, and the one turned off stays off");
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!.Item.ContentSourceId.Should().Be(sourceId);
        await Assets(host).QueueMissingAsync([], host.Eligible.Ids, CancellationToken.None);
        (await CountImagesAsync()).Should().Be(images + 1, "one image of the post had no copy yet");
        (await Assets(host).ClaimAsync([], host.Eligible.Ids, CancellationToken.None))!.ContentSourceId.Should().Be(sourceId);

        Task<long> CountImagesAsync() => ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.source_assets WHERE kind = 'image'");
    }

    private async Task SetOperatorStateAsync(
        SyncHost host,
        string connectionString,
        string sourceKey)
    {
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "INSERT INTO scfd.catalog_sources (key, is_turned_on, updated_at, updated_by) VALUES (@key, true, now(), 'operator')", ("key", CatalogKey));
        var id = await ContentStoreProbe.ScalarAsync<Guid>(connectionString,
            "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", sourceKey));
        (await host.RunAsync<IContentSourceSettingsRepository, Result>(repository =>
            repository.UpdateModelProcessingModeAsync(id, ModelProcessingModeType.Manual, _clock.GetUtcNow()))).IsSuccess.Should().BeTrue();
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.content_source_settings SET catalog_key = @key WHERE content_source_id = @id", ("key", CatalogKey), ("id", id));
    }

    /// <summary>Stores a post, a queued run, a delivered event, switched schedules and copies of the source's media.</summary>
    /// <remarks>A schedule and a copy are due and an image has no copy, so a host that loads the source finds work.</remarks>
    private async Task StoreHistoryAsync(
        SyncHost host,
        string connectionString,
        string sourceKey)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var source = EngineHost.Data(await registry.GetAllContentSourcesAsync()).Single(row => row.Key == sourceKey);
        PipelineModel[] pipelines = [.. EngineHost.Data(await registry.GetAllPipelinesAsync()).Where(row => row.ContentSourceId == source.Id).Take(2)];
        var (scheduled, queued) = (pipelines[0], pipelines[1]);

        var schedules = services.GetRequiredService<IPipelineScheduleService>();
        (await schedules.ChangeAsync(scheduled.Id, WorkType.Capture, row => row with { IsEnabled = true })).IsSuccess.Should().BeTrue();
        (await schedules.ChangeAsync(scheduled.Id, WorkType.Check, row => row with { IsEnabled = false })).IsSuccess.Should().BeTrue();
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.schedules SET next_due_at = @due WHERE pipeline_id = @id", ("due", _clock.GetUtcNow().AddHours(-1)), ("id", scheduled.Id));

        string url = new Uri(source.Url, "/history/1").AbsoluteUri;
        PostMedia[] images = [.. new[] { "copied", "missing" }.Select(name => new PostMedia { Type = MediaType.Image, Url = $"{url}/{name}.jpg" })];
        EngineHost.Data(await services.GetRequiredService<IPostBroker>().SaveCaptureAsync(source.Id, null, new Capture
        {
            ExternalKey = "history-1", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = _clock.GetUtcNow(),
            Body = "text"u8.ToArray(), ContentProjection = "text", HttpStatus = 200, ContentType = "text/html",
        }, PostStoreTests.Envelope("History", "text") with { Media = images }));
        var tenant = EngineHost.Data(await registry.RegisterTenantAsync(new() { Slug = "history", Name = "History" }));
        var delivery = services.GetRequiredService<IDeliveryBroker>();
        var subscription = EngineHost.Data(await delivery.SubscribeAsync(new() { TenantId = tenant.Id, PipelineId = queued.Id, BackfillModeType = BackfillModeType.Live }));
        await delivery.PullUntilAsync(subscription.Id, page => page.Data.Count == 1, cursor: null, limit: 100);
        EngineHost.Data(await services.GetRequiredService<IRunBroker>().StartAsync(queued.Id));

        // Every copy is done but the source's own icon, which is due.
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.source_image_policy SET collect_after = '-infinity'");
        await Assets(host).QueueMissingAsync([], host.Eligible.Ids, CancellationToken.None);
        await ContentStoreProbe.ExecuteAsync(connectionString, "DELETE FROM scfd.source_assets WHERE origin_url = @url", ("url", images[1].Url));
        await ContentStoreProbe.ExecuteAsync(connectionString, """
            UPDATE scfd.source_assets SET file_id = gen_random_uuid(), outcome = 'copied', bytes = 1, finished_at = now()
            WHERE NOT (content_source_id = @id AND kind = 'favicon')
            """, ("id", source.Id));
    }

    private static PostgresContentSourceAssetRepository Assets(SyncHost host) => new(
        host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), Options.Create(new SourceFetchOptions()), [],
        host.Services.GetRequiredService<IUtcClock>());
}
