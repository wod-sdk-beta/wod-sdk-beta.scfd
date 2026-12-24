using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Engine;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Checks that no write needs a second connection while it holds a lock.</summary>
[Collection("Post delivery transactions")]
public sealed class PoolOfOneTests
{
    private const string Title = "2 xonali kvartira";
    private const string Text = "Ijaraga 2 xonali kvartira. Narxi 500 USD oyiga. Depozit: 500 USD.";

    [Fact]
    public async Task Completions_ShouldFinish_WhenThePoolHoldsOneConnection()
    {
        await using var host = await EngineHost.StartAsync(services => services.PostConfigure<ScfdModuleOptions>(options => options.ConnectionString =
            new NpgsqlConnectionStringBuilder(options.ConnectionString) { MaxPoolSize = 1, Timeout = 3 }.ConnectionString));
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/events/1", """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"The fixture event",
            "description":"A music concert.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();

        foreach (var type in new[] { WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.Capture })
        {
            var run = EngineHost.Data(await runs.StartAsync(pipeline, type));
            await host.DrainAsync();
            EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
        }
    }

    [Fact]
    public async Task MainWritePaths_ShouldFinish_WhenThePoolHoldsOneConnection()
    {
        var logs = new RecordedLogs();
        // A second connection asked for while the only one is held fails after the pool's wait.
        await using var host = await PostExtractionTests.StartAsync(enabled: true, services =>
        {
            services.PostConfigure<ScfdModuleOptions>(options => options.ConnectionString =
                new NpgsqlConnectionStringBuilder(options.ConnectionString) { MaxPoolSize = 1, Timeout = 3 }.ConnectionString);
            services.AddSingleton<ILoggerProvider>(logs);
            services.AddScfdSelectorDemand();
            services.AddSingleton<ISourceAdapter>(new SectionImpliedTagsTests.OlxCatalog());
            services.AddScfdEngine();
            PlanSamples.Load(services, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit));
        }, PostExtractionTests.Want("listing", "real-estate"));
        var demandExpiry = TimeSpan.FromMinutes(1);

        // The plan sync a host runs at startup.
        (await host.Scoped.SyncScfdContentPackagesAsync(CancellationToken.None)).ValueOrThrow();
        var olx = await SectionImpliedTagsTests.OlxAsync(host);
        var apartments = await olx.PipelineAsync(SectionImpliedTagsTests.ApartmentsUrl);
        var selector = PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "listings", Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Listing] },
        }));

        // A capture whose section implies its tags, then plain captures, an observation, a merge and an unmerge.
        host.Clock.Advance(demandExpiry);
        var implied = await olx.SaveAsync(apartments, "IDpool", Title, Text);
        implied.Post.Base.Tags.Should().HaveCount(3);
        var first = await host.SaveAsync("first", Title, Text + " Birinchi.");
        var second = await host.SaveAsync("second", Title, Text + " Ikkinchi.");
        PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = "first", SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 }));
        var merge = PostHost.Value(await host.Posts.MergeAsync(first.Post.Id, second.Post.Id));
        PostHost.Value(await host.Posts.UnmergeAsync(merge.Id));

        // A tags answer and an extraction answer, each reading the demand again under the posts lock.
        host.Clock.Advance(demandExpiry);
        var tags = ScriptedAiModelCaller.Answer(TagsHost.Answer("listing", [new { node = "real-estate/apartments", primary = true }],
            ["rent"], timeframe: "evergreen"));
        host.Caller.Enqueue(tags, tags);
        (await host.Tags.ProcessDueAsync()).Should().Be(2);
        var listing = ScriptedAiModelCaller.Answer(ModelAnswers.Listing());
        host.Caller.Enqueue(listing, listing, listing);
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(3);

        // A subscribe with a backfill and a selector change, both followed by the extraction hook.
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, PipelineId = apartments }));
        PostHost.Value(await host.Delivery.SetSelectorAsync(selector.Id,
            new SelectorUpdate { Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Listing, SubjectType.Event] } }));
        logs.Text.Should().NotContain("Selector change hook");

        // A manual run, a scheduler tick and a claim tick.
        var stalls = await host.ScalarAsync<Guid>("SELECT id FROM scfd.pipelines WHERE name=@name", ("name", "Market · stalls"));
        PostHost.Value(await host.Scoped.GetRequiredService<IRunBroker>().StartAsync(stalls, WorkType.Capture));
        // A plan's schedules arrive turned off.
        await host.ScalarAsync<long>("WITH turned_on AS (UPDATE scfd.schedules SET is_enabled=true RETURNING 1) SELECT count(*) FROM turned_on");
        host.Clock.Advance(TimeSpan.FromHours(3));
        (await host.Scoped.GetRequiredService<RunScheduler>().QueueDueAsync()).Should().BePositive();
        (await host.Scoped.GetRequiredService<WorkClaimer>().ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull();
    }
}
