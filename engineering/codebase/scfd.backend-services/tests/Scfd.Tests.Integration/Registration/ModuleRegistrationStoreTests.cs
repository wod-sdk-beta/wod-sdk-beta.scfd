using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.Engine;
using Scfd.Tests.Shared;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Integration.Registration;

/// <summary>The registry over a real store: rows the schema accepts, and the key store core's scheme reads.</summary>
public sealed class ModuleRegistrationStoreTests
{
    private const string OperatorKey = "hv_IntegrationOperatorKey0000000000";

    [Fact]
    public async Task DeclareContentPublisher_ShouldKeepOneRowAndRefuseTheOther_WhenConcurrentDeclarationsShareAName()
    {
        await using var host = await ModuleHost.StartAsync();
        using var firstScope = host.Services.CreateScope();
        using var secondScope = host.Services.CreateScope();
        var first = ModuleSourceDeclarer.From(firstScope.ServiceProvider);
        var second = ModuleSourceDeclarer.From(secondScope.ServiceProvider);
        var spec = new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey("example"), Name = "Example", Description = "The first description." };

        var results = await Task.WhenAll(
            first.DeclareContentPublisherAsync(spec),
            second.DeclareContentPublisherAsync(spec with { Key = new OrganizationKey("example_uz"), Name = "EXAMPLE", Description = "The second description." }));

        results.Should().ContainSingle(result => result is Result<ContentPublisherDto>.Success);
        results.Where(result => result is Result<ContentPublisherDto>.Failure).Select(result => Error(result)).Should().ContainSingle().Which.Type.Should().Be(AppErrorType.Conflict);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_publishers WHERE lower(name) = 'example'")).Should().Be(1);
    }

    [Fact]
    public async Task DeclareContentPublisher_ShouldRefuseANewKeyUnderAHeldName_NamingTheNameAndTheHolder()
    {
        await using var host = await ModuleHost.StartAsync();
        var declarations = ModuleSourceDeclarer.From(host.Services.CreateScope().ServiceProvider);
        var spec = new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey("example"), Name = "Example", Description = "The first description." };
        (await declarations.DeclareContentPublisherAsync(spec)).ValueOrThrow();

        var refused = Error(await declarations.DeclareContentPublisherAsync(spec with { Key = new OrganizationKey("example_uz"), Name = "EXAMPLE" }));

        refused.Type.Should().Be(AppErrorType.Conflict);
        refused.Message.Should().Contain("'EXAMPLE'").And.Contain("'example'").And.Contain("'example_uz'");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.content_publishers")).Should().Be(1);
        (await declarations.DeclareContentPublisherAsync(spec)).ValueOrThrow().Key.Should().Be("example");
    }

    [Fact]
    public async Task DeclareContentSource_ShouldRefuseAHeldKeyFromAnotherPublisher_AndNotPauseTheSource()
    {
        await using var host = await ModuleHost.StartAsync();
        var declarer = Broker(host).Declarer();
        var spec = ContentSourceSpecs.Web("held.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await declarer.PublisherKeyAsync("held.uz") };
        var source = (await declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec })).ValueOrThrow();
        var intruder = await declarer.PublisherKeyAsync("intruder.uz");
        var before = (await Broker(host).GetContentSourceAsync(source.Id)).ValueOrThrow();

        var refused = Error(await declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec with { ContentPublisherKey = intruder } }));

        refused.Type.Should().Be(AppErrorType.Conflict);
        refused.Message.Should().Contain("held_uz_source");
        var after = (await Broker(host).GetContentSourceAsync(source.Id)).ValueOrThrow();
        after.Status.Should().Be(ContentSourceStatus.Active).And.Be(before.Status);
        after.ContentPublisherId.Should().Be(before.ContentPublisherId).And.Be(source.ContentPublisherId);
        after.ModelProcessingModeType.Should().Be(before.ModelProcessingModeType);
        after.CatalogKey.Should().Be(before.CatalogKey);
        after.IsTurnedOn.Should().Be(before.IsTurnedOn);
        after.Should().BeEquivalentTo(before, "the refused declaration changed nothing on the source");
        (await declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec with { Name = "Renamed" } })).ValueOrThrow()
            .Should().Match<ContentSourceModel>(model => model.Name == "Renamed" && model.Status == ContentSourceStatus.Active);
    }

    [Fact]
    public async Task RegisterContentSource_ShouldStoreSnakeCaseTextAndJsonb_WhenTheSchemaChecksThem()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);

        var source = (await broker.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = (ContentSourceSpecs.Web("@WoWTwo") with { PlatformInstanceType = PlatformInstanceType.YouTube, Url = new Uri("https://www.youtube.com/@wowtwo") }) with { ContentPublisherKey = await broker.Declarer().PublisherKeyAsync("@WoWTwo") },
            CapabilityPolicy = new CapabilityPolicy { MonthUsd = 30m },
        })).ValueOrThrow();

        (await host.ScalarAsync<string>($"SELECT platform_instance_type::text || '|' || key || '|' || url FROM scfd.content_sources WHERE id = '{source.Id}'"))
            .Should().Be("you_tube|wowtwo_source|https://www.youtube.com/@wowtwo");
        (await host.ScalarAsync<string>($"SELECT capability_policy ->> 'monthUsd' FROM scfd.content_source_settings WHERE content_source_id = '{source.Id}'")).Should().Be("30");
    }

    [Fact]
    public async Task UpdatedAt_ShouldBeSet_WhenARowIsUpdatedThroughEfOrSql()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = (await Broker(host).Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("afisha.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Broker(host).Declarer().PublisherKeyAsync("afisha.uz") },
        })).ValueOrThrow();
        var sourceTime = $"SELECT updated_at FROM scfd.content_source_settings WHERE content_source_id = '{source.Id}'";
        var sourceCreationTime = $"SELECT created_at FROM scfd.content_source_settings WHERE content_source_id = '{source.Id}'";
        var publisherTime = $"SELECT updated_at FROM scfd.content_publishers WHERE id = '{source.ContentPublisherId}'";
        var declaredAt = host.Clock.GetUtcNow().UtcDateTime;
        (await host.ScalarAsync<DateTime>(sourceCreationTime)).Should().Be(declaredAt);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().Be(declaredAt);

        host.Clock.Advance(TimeSpan.FromHours(1));
        using (var scope = host.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<IContentSourceModeService>()
                .UpdateModelProcessingModeAsync(source.Id, ModelProcessingModeType.Manual)).Should().BeOfType<Result.Success>();
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));

        host.Clock.Advance(TimeSpan.FromHours(1));
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
            (await db.ContentPublishers.SingleAsync(row => row.Id == source.ContentPublisherId)).Description = "Listings";
            var storedSource = await db.ContentSourceSettings.SingleAsync(row => row.ContentSourceId == source.Id);
            storedSource.CreatedAt = host.Clock.GetUtcNow();
            storedSource.StateSince = host.Clock.GetUtcNow();
            await db.SaveChangesAsync();
        }
        (await host.ScalarAsync<DateTime>(sourceCreationTime)).Should().Be(declaredAt);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));
        (await host.ScalarAsync<DateTime>(publisherTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));

        host.Clock.Advance(TimeSpan.FromHours(1));
        var repository = new PostgresContentSourceCatalogRepository(
            host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), new UtcClock(host.Clock));
        await repository.StampRangeAsync("test.afisha", [source.Id]);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));

        host.Clock.Advance(TimeSpan.FromHours(1));
        await host.ScalarAsync<object?>($"UPDATE scfd.content_source_settings SET catalog_key = NULL, updated_at = created_at WHERE content_source_id = '{source.Id}'");
        await repository.RecordSetUpAsync("test.afisha", [source.Id], overrideOff: false);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task DeclarePipeline_ShouldStoreScheduleRowsAndActiveState_WhenTheContentSourceIsDeclared()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var tenant = (await broker.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var source = (await broker.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("afisha.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await broker.Declarer().PublisherKeyAsync("afisha.uz") },
        })).ValueOrThrow();

        var pipeline = (await broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            
            ContentSourceId = source.Id,
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
        })).ValueOrThrow();

        (await host.ScalarAsync<string>($"SELECT status || '|' || scope_key || '|' || ai_mode_type FROM scfd.pipelines WHERE id = '{pipeline.Id}'"))
            .Should().Be("active|*|off");
        (await host.ScalarAsync<string>($"SELECT type || '|' || mode_type || '|' || every_interval::text FROM scfd.schedules WHERE pipeline_id = '{pipeline.Id}'"))
            .Should().Be("post_preview_capture|interval|01:00:00");
    }

    [Fact]
    public async Task FindLiveByHash_ShouldAnswerALiveTenantKeyAndForgetItOnceRevoked_WhenTheSchemeAsks()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var tenant = (await broker.RegisterTenantAsync(new TenantRegistration { Slug = "haven", Name = "Haven" })).ValueOrThrow();
        var issued = (await broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue { Name = "supply", Scopes = [ScfdScopeConstants.EventsRead] })).ValueOrThrow();

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var record = await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>()
                .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(issued.Secret), CancellationToken.None);

            record.Should().Match<ApiKeyRecord>(key => key.Id == issued.Key.Id.ToString() && key.Name == "supply");
            record!.Scopes.Should().Equal(ScfdScopeConstants.EventsRead);

            await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>().TouchAsync(record.Id, host.Clock.GetUtcNow(), CancellationToken.None);
        }

        (await broker.GetApiKeyAsync(issued.Key.Id)).ValueOrThrow().LastUsedAtUtc.Should().Be(host.Clock.GetUtcNow());

        (await broker.RevokeApiKeyAsync(tenant.Id, issued.Key.Id)).ValueOrThrow();

        await using var after = host.Services.CreateAsyncScope();
        (await after.ServiceProvider.GetRequiredService<IApiKeyRepository>()
            .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(issued.Secret), CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task FindLiveByHash_ShouldForgetAKey_WhenItExpired()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var tenant = (await broker.RegisterTenantAsync(new TenantRegistration { Slug = "sift", Name = "Sift" })).ValueOrThrow();
        var issued = (await broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = "short",
            Scopes = [ScfdScopeConstants.PostsRead],
            ExpiresAtUtc = host.Clock.GetUtcNow().AddHours(1),
        })).ValueOrThrow();

        host.Clock.Advance(TimeSpan.FromHours(2));

        await using var scope = host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>()
            .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(issued.Secret), CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task FindLiveByHash_ShouldGrantEveryScopeToTheOperatorKey_WhenItIsConfigured()
    {
        await using var host = await ModuleHost.StartAsync(OperatorKey);

        await using var scope = host.Services.CreateAsyncScope();
        var record = await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>()
            .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(OperatorKey), CancellationToken.None);

        record!.Id.Should().Be(ApiKeyConstants.OperatorKeyId);
        record.Scopes.Should().BeEquivalentTo(ScfdScopeConstants.All);
    }

    [Fact]
    public async Task DeclareContentSource_ShouldRefuseAPublisherKeyNoCodeDeclared_NamingTheContentSourceAndTheKey()
    {
        await using var host = await ModuleHost.StartAsync();
        var declarer = Broker(host).Declarer();
        var declaration = new ContentSourceRegistration { Spec = ContentSourceSpecs.Web("olx.uz", ContentSourceReadMethod.Sitemap) };

        var unknown = Error(await declarer.DeclareContentSourceAsync(declaration));
        await declarer.PublisherIdAsync("other.uz");
        var wrong = Error(await declarer.DeclareContentSourceAsync(declaration));

        new[] { unknown, wrong }.Should().OnlyContain(error => error.Type == AppErrorType.Conflict
            && error.Message.Contains("olx_uz_source") && error.Message.Contains("publisher olx_uz,"));
        (await Broker(host).GetAllContentSourcesAsync()).ValueOrThrow().Should().BeEmpty();

        var filed = (await declarer.DeclareContentSourceAsync(declaration with { Spec = declaration.Spec with { ContentPublisherKey = await declarer.PublisherKeyAsync("olx.uz") } })).ValueOrThrow();
        filed.ContentPublisherId.Should().Be(await declarer.PublisherIdAsync("olx.uz"));
    }

    [Fact]
    public async Task UpdatePipeline_ShouldFinishBesideACompletingListing_WhenItListsACheckSchedule()
    {
        const string site = "https://beside.example.test", listing = site + "/sitemap.xml", ad = site + "/events/1";
        await using var host = await EngineHost.StartAsync();
        var finder = (await host.RegisterAsync("beside.example.test")).PipelineId;
        var edited = (await host.RegisterAsync("beside.example.test", pipelineScope: new() { Url = listing })).PipelineId;
        host.Fetcher.Set(listing, $"<urlset><url><loc>{ad}</loc></url></urlset>", "application/xml");
        host.Fetcher.Set(ad, """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        (await runs.StartAsync(finder, WorkType.Capture)).ValueOrThrow();
        await host.DrainAsync();
        (await runs.StartAsync(edited, WorkType.Capture)).ValueOrThrow();
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await rival.LockPostsAsync(held, CancellationToken.None);

        // The update asks for the posts lock first; the listing then does, with a key share of the update's row.
        var updating = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().UpdatePipelineAsync(edited, new()
        {
            Name = "Edited", Scope = new() { Url = listing }, Schedules = [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }],
        });
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var completing = host.ProcessAsync();
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 2);
        await held.CommitAsync();

        await Task.WhenAll(updating, completing).WaitAsync(TimeSpan.FromSeconds(30));
        (await updating).ValueOrThrow().Schedules.Should().ContainSingle().Which.Type.Should().Be(WorkType.Check);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE state='running'")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(2, "the listing recorded the ad it found");
    }

    [Fact]
    public async Task UpdatePipeline_ShouldStillEditARow_WhenItsStoredScopeHasAParameterNamedUrl()
    {
        const string address = "https://events.uz/concerts";
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var source = (await broker.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("events.uz", ContentSourceReadMethod.Sitemap) with
            {
                ContentPublisherKey = await broker.Declarer().PublisherKeyAsync("events.uz"),
            },
        })).ValueOrThrow();
        var declared = (await broker.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id, Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Manual, IsEnabled = true }],
        })).ValueOrThrow();
        // A row written before the name was refused.
        await host.ScalarAsync<Guid>($$$"""
            UPDATE scfd.pipelines SET scope = '{"parameters":{"url":"{{{address}}}"}}', scope_key = 'url={{{Uri.EscapeDataString(address)}}}'
            WHERE id = '{{{declared.Id}}}' RETURNING id
            """);
        var stored = (await Broker(host).GetPipelineAsync(declared.Id)).ValueOrThrow();

        var edited = (await Broker(host).UpdatePipelineAsync(declared.Id, new() { Name = "Turned off", Scope = stored.Scope, Schedules = [] })).ValueOrThrow();
        var moved = Error(await Broker(host).UpdatePipelineAsync(declared.Id, new()
        {
            Scope = stored.Scope with { IsRestrictedToPath = false, Parameters = new Dictionary<string, string> { ["url"] = address + "/more" } },
            Schedules = [],
        }));

        (edited.Name, edited.ScopeKey, edited.Scope.Parameters["url"]).Should().Be(("Turned off", stored.ScopeKey, address));
        edited.Schedules.Should().ContainSingle().Which.IsEnabled.Should().BeFalse();
        moved.Type.Should().Be(AppErrorType.Validation);
    }

    private static IRegistrationBroker Broker(ModuleHost host) =>
        host.Services.CreateScope().ServiceProvider.GetRequiredService<IRegistrationBroker>();

    private static AppError Error<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected a failure.");
}
