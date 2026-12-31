using Scfd.Tests.Shared;
using System.Text;
using AwesomeAssertions;
using Scfd.Tests.Integration.Engine;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Catalog;

/// <summary>The source catalog's gates over PostgreSQL: an off source never schedules, runs or shows.</summary>
public sealed class ContentSourceCatalogGateTests
{
    private static readonly ScheduleDeclaration Hourly = new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };

    [Fact]
    public async Task OffContentSource_ShouldBeNoSchedulerCandidate_UntilItsEntryIsTurnedOnAgain()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(schedules: [Hourly]);
        using var scope = host.Services.CreateScope();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        await CatalogSql.TurnOffAsync(host.ConnectionString, source);

        (await engine.QueueDueAsync()).Should().Be(0, "an off source is never a candidate");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);

        (await engine.QueueDueAsync()).Should().Be(1, "turning on resumes the schedule as it was");
    }

    [Fact]
    public async Task OffContentSource_ShouldRefuseManualRunsAndResume_WithTheTurnedOffReason()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        await CatalogSql.TurnOffAsync(host.ConnectionString, await ContentSourceOfAsync(scope, registration.PipelineId));

        var started = await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture);

        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, true)).Status.Should().Be(PipelineStatus.Paused, "a pause is never refused");

        var resumed = await runs.SetPausedAsync(registration.PipelineId, false);

        foreach (var refusal in new[] { started.Should().BeOfType<Result<RunModel>.Failure>().Subject.Error, resumed.Should().BeOfType<Result<PipelineModel>.Failure>().Subject.Error })
        {
            refusal.Type.Should().Be(AppErrorType.Forbidden);
            refusal.Message.Should().StartWith(ContentSourceCatalogConstants.TurnedOffReason);
        }
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(registration.PipelineId))
            .Status.Should().Be(PipelineStatus.Paused, "a refused resume changes nothing");
    }

    [Fact]
    public async Task OffContentSource_ShouldLeaveQueuedWorkQueuedAndUnclaimed_UntilItsEntryIsTurnedOnAgain()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync();
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        await CatalogSql.TurnOffAsync(host.ConnectionString, await ContentSourceOfAsync(scope, registration.PipelineId));

        (await host.ProcessAsync()).Should().BeFalse("the claim leaves an off source's work alone");

        host.Fetcher.Calls.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE state='queued'")).Should().Be(1);

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);

        (await host.ProcessAsync()).Should().BeTrue();
        host.Fetcher.Calls.Should().Equal("https://mstar.uz/sitemap.xml");
    }

    [Fact]
    public async Task OffContentSource_ShouldRefuseCaptureWrites_AndWriteNothing()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);

        EngineHost.Data(await posts.SaveCaptureAsync(source, null, CaptureOf(host, "one"), EnvelopeOf("One"))).IsPostCreated.Should().BeTrue();

        await CatalogSql.TurnOffAsync(host.ConnectionString, source);

        var refused = await posts.SaveCaptureAsync(source, null, CaptureOf(host, "two"), EnvelopeOf("Two"));

        refused.Should().BeOfType<Result<CaptureSaveResult>.Failure>().Subject.Error.Message.Should().StartWith(ContentSourceCatalogConstants.TurnedOffReason);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);

        EngineHost.Data(await posts.SaveCaptureAsync(source, null, CaptureOf(host, "two"), EnvelopeOf("Two"))).IsPostCreated.Should().BeTrue();
    }

    [Fact]
    public async Task OffContentSource_ShouldLeaveTheOverviewButStillAnswerByIdAndInTheList_WithTurnedOnFalse()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var overview = scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);

        EngineHost.Data(await overview.GetAllOverviewsAsync()).Should().ContainSingle(item => item.ContentSourceId == source && item.CatalogKey == null);
        EngineHost.Data(await registry.GetContentSourceAsync(source)).Should().Match<ContentSourceModel>(model => model.IsTurnedOn && model.CatalogKey == null);

        await CatalogSql.TurnOffAsync(host.ConnectionString, source);

        EngineHost.Data(await overview.GetAllOverviewsAsync()).Should().BeEmpty("the Sources page lists turned-on sources only");
        EngineHost.Data(await registry.GetContentSourceAsync(source)).Should().Match<ContentSourceModel>(model => !model.IsTurnedOn && model.CatalogKey == CatalogSql.Key);
        EngineHost.Data(await registry.GetAllContentSourcesAsync()).Should().ContainSingle(model => model.Id == source && !model.IsTurnedOn);

        var sections = EngineHost.Data(await registry.GetAllPipelinesAsync());

        sections.Should().HaveCount(1, "the pipelines stay");

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);
        var back = EngineHost.Data(await overview.GetAllOverviewsAsync()).Should().ContainSingle().Subject;

        back.CatalogKey.Should().Be(CatalogSql.Key);
    }

    [Fact]
    public async Task TurningAnEntryOffAndOn_ShouldResumeTheContentSourceAsItWas_AndDeleteNothing()
    {
        var catalog = new TestCatalog("test", TestCatalog.Entry(CatalogSql.Key));
        await using var host = await StartAsync(catalog);
        var registration = await host.RegisterAsync(schedules: [Hourly]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var source = await ContentSourceOfAsync(scope, registration.PipelineId);
        EngineHost.Data(await ContentSourceRunControls.SetAsync(scope.ServiceProvider, source, mode: ModelProcessingModeType.Manual));
        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, true));
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        EngineHost.Data(await posts.SaveCaptureAsync(source, null, CaptureOf(host, "one"), EnvelopeOf("One")));
        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, false));
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        EngineHost.Data(await ContentSourceRunControls.SetAsync(scope.ServiceProvider, source, ContentSourceStatus.Unavailable));
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", CatalogSql.Key), ("id", source));
        var before = await SnapshotAsync(host, registry, registration.PipelineId, source);
        var broker = scope.ServiceProvider.GetRequiredService<ContentSourceCatalogBroker>();

        var off = EngineHost.Data(await broker.SwitchAsync(CatalogSql.Key, false, "subject-1"));

        (await SnapshotAsync(host, registry, registration.PipelineId, source)).Should().Be(before, "turning off changes no row");

        var on = EngineHost.Data(await broker.SwitchAsync(CatalogSql.Key, true, "subject-2"));

        off.Status.Should().Be(CatalogStatus.Off);
        on.Status.Should().Be(CatalogStatus.On);
        catalog.SetUps.Should().BeEmpty("an entry that has sources sets nothing up when it is turned on again");
        (await SnapshotAsync(host, registry, registration.PipelineId, source)).Should().Be(before,
            "status, schedules, sections, mode and every row count come back as they were");
        before.ModeType.Should().Be(ModelProcessingModeType.Manual);
        before.ContentSourceStatus.Should().Be(ContentSourceStatus.Unavailable);
        before.Counts.Should().Be("1,1,1,1,1", "one source, pipeline, post, run and schedule exist, and none was deleted");
    }

    private static async Task<Guid> ContentSourceOfAsync(IServiceScope scope, Guid pipelineId) =>
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId)).ContentSourceId;

    private static Task<EngineHost> StartAsync(params IContentSourceCatalog[] catalogs) => EngineHost.StartAsync(services =>
    {
        services.AddScfdContentSources();
        foreach (var catalog in catalogs)
            services.AddSingleton(catalog);
    });

    private static async Task<Snapshot> SnapshotAsync(
        EngineHost host,
        IRegistrationBroker registry,
        Guid pipelineId,
        Guid contentSourceId)
    {
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(pipelineId));
        var source = EngineHost.Data(await registry.GetContentSourceAsync(contentSourceId));
        string counts = await host.ScalarAsync<string>("""
            SELECT (SELECT count(*) FROM scfd.content_source_settings) || ',' || (SELECT count(*) FROM scfd.pipelines) || ',' || (SELECT count(*) FROM scfd.posts)
                || ',' || (SELECT count(*) FROM scfd.runs) || ',' || (SELECT count(*) FROM scfd.schedules)
            """);

        return new Snapshot(source.ModelProcessingModeType, source.Status, pipeline.Status, pipeline.PauseReasonType,
            string.Join(";", pipeline.Schedules.Select(schedule => $"{schedule.Type}/{schedule.IsEnabled}/{schedule.Every}/{schedule.ModeType}")), counts);
    }

    private sealed record Snapshot(
        ModelProcessingModeType ModeType,
        ContentSourceStatus ContentSourceStatus,
        PipelineStatus PipelineStatus,
        PipelinePauseReasonType? ReasonType,
        string Schedules,
        string Counts);

    private static Capture CaptureOf(EngineHost host, string key) => new()
    {
        ExternalKey = key, Url = $"https://mstar.uz/{key}", RequestUrl = $"https://mstar.uz/{key}", FinalUrl = $"https://mstar.uz/{key}",
        CapturedAtUtc = host.Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes(key), ContentProjection = key, HttpStatus = 200, ContentType = "text/html",
    };

    private static PostEnvelope EnvelopeOf(string title) => new()
    {
        Type = PostType.Event, Title = title, Text = title, Language = new PostLanguage { Code = "en" },
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };
}
