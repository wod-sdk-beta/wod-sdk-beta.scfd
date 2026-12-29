using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ScfdAdapters.Tests.Integration.Marketplace;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>OLX's <c>robots.txt</c> disallows the address its pipelines started at, so an upgrade moves them.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxStartAddressTests
{
    private const string Sorted = "?search%5Border%5D=created_at%3Adesc";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upgrade_ShouldMoveThePipelineAndItsQueuedRun_AndAddNoSecondPipeline(bool isPlanned)
    {
        await using var connectionString = await SetupHost.NewDatabaseAsync();
        var clock = SetupHost.NewClock();
        var files = new InMemoryFiles(new FakeFilesOptions(), clock);
        var origin = new FakeOrigin(clock);
        var target = OlxPipelinePlan.Declaration.Targets.Single(row => row.Key == OlxPipelinePlan.ApartmentsRent);
        origin.Serve(target.Url, OlxSection.Grid(OlxSection.AdUrl("Aa001")));
        origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        Guid pipelineId;
        string kept, stored;
        await using (var before = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, services =>
        {
            Compose(services, origin);
            services.Configure<MigrationOptions>(ScfdModuleConstants.MigrationSetName, options => options.AllowRollback = true);
            if (!isPlanned)
                services.RemoveAll<PipelinePlanDeclaration>();
        })))
        {
            pipelineId = isPlanned
                ? await before.ScalarAsync<Guid>($"SELECT id FROM scfd.pipelines WHERE target_key = '{target.Key}'")
                : (await DeclareAsync(before, target.Url)).Id;
            await before.ExecuteAsync($"UPDATE scfd.schedules SET is_enabled = true WHERE pipeline_id = '{pipelineId}' AND type = 'capture'");
            await before.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(pipelineId));
            await before.DrainAsync();
            await before.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(pipelineId));
            // The rows and the queued run as the release before 105 left them.
            await before.ExecuteAsync($$"""
                UPDATE scfd.pipelines SET scope = jsonb_set(scope, '{url}', to_jsonb((scope ->> 'url') || '{{Sorted}}')),
                    scope_key = scope_key || '{{Uri.EscapeDataString(Sorted)}}', plan = jsonb_set(plan, '{url}', to_jsonb((plan ->> 'url') || '{{Sorted}}'))
                WHERE id = '{{pipelineId}}';
                UPDATE scfd.runs SET frozen = jsonb_set(frozen, '{pipeline,scope,url}', to_jsonb((frozen #>> '{pipeline,scope,url}') || '{{Sorted}}')) WHERE status = 'queued';
                UPDATE scfd.work_item SET target = target || '{{Sorted}}' WHERE state = 'queued';
                """);
            await before.ValueAsync<IMigrationSetRegistry, IReadOnlyList<string>>(sets =>
                sets.GetRunner(ScfdModuleConstants.MigrationSetName).RollbackAsync(targetOrdinal: 104, CancellationToken.None));
            // The capture schedule, the link with who found it, and the runs.
            kept = $"""
                SELECT concat_ws(E'\n', (SELECT string_agg(s.xmin || to_jsonb(s)::text, '') FROM scfd.schedules s WHERE s.pipeline_id = '{pipelineId}' AND s.type = 'capture'),
                    (SELECT string_agg(l.id || f.xmin::text || to_jsonb(f)::text, '') FROM scfd.post_links l JOIN scfd.post_link_pipelines f ON f.link_id = l.id WHERE f.pipeline_id = '{pipelineId}'),
                    (SELECT string_agg(r.xmin || (to_jsonb(r) - 'is_enumeration_complete')::text, '' ORDER BY r.id) FROM scfd.runs r))
                """;
            stored = await before.ScalarAsync<string>(kept);
        }

        await using var host = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, services => Compose(services, origin)));

        var pipelines = await host.ValueAsync<IRegistrationBroker, IReadOnlyList<PipelineModel>>(registry => registry.ListPipelinesAsync());
        pipelines.Select(row => row.TargetKey).Should().BeEquivalentTo(OlxPipelinePlan.Declaration.Targets.Select(row => row.Key), "each target has one pipeline");
        var moved = pipelines.Single(row => row.TargetKey == target.Key);
        (moved.Id, moved.Scope.Url).Should().Be((pipelineId, target.Url));
        (await host.ScalarAsync<string>($"SELECT plan ->> 'url' FROM scfd.pipelines WHERE id = '{pipelineId}'")).Should().Be(target.Url);
        (await host.ScalarAsync<string>(kept)).Should().Be(stored).And.Contain("link_id", "the first run found an ad");

        await host.DrainAsync();

        (await host.RunsAsync(pipelineId)).Should().Equal(
            "capture completed exhausted captured=1 unchanged=0 failed=0 requests=2",
            "capture completed exhausted captured=0 unchanged=1 failed=0 requests=2");
        origin.Requests.Should().OnlyContain(url => !url.Contains('?'));
        (await host.ScalarAsync<bool>("SELECT bool_and(paused_until IS NULL) FROM scfd.host_lane")).Should().BeTrue("no read was refused");
    }

    [Fact]
    public async Task UpdatePipeline_ShouldStillTurnOffAFilteredPipeline_ThatNoOneCouldDeclareNow()
    {
        var clock = SetupHost.NewClock();
        await using var host = await SetupHost.StartAsync(clock, services => Compose(services, new FakeOrigin(clock)));
        const string plain = "https://www.olx.uz/nedvizhimost/kvartiry/samarkand/";
        var pipeline = await DeclareAsync(host, plain);
        await host.ExecuteAsync($$"""
            UPDATE scfd.pipelines SET scope = jsonb_set(scope, '{url}', to_jsonb((scope ->> 'url') || '{{Sorted}}')), scope_key = scope_key || '{{Uri.EscapeDataString(Sorted)}}'
            WHERE id = '{{pipeline.Id}}'
            """);

        var off = await UpdateAsync(host, pipeline.Id, plain + Sorted, null);
        var tuned = await UpdateAsync(host, pipeline.Id, plain + Sorted, new() { MaxItems = 5 });
        var filtered = await UpdateAsync(host, pipeline.Id, plain + "?search%5Bfilter_float_price%3Ato%5D=1000", null);

        off.Should().BeOfType<Result<PipelineModel>.Success>().Subject.Value.Schedules.Should().OnlyContain(row => !row.IsEnabled);
        foreach (var refused in new[] { tuned, filtered })
        {
            var error = refused.Should().BeOfType<Result<PipelineModel>.Failure>().Subject.Error;
            error.Type.Should().Be(AppErrorType.Validation);
            error.Message.Should().Contain("robots.txt");
        }
    }

    private static void Compose(IServiceCollection services, FakeOrigin origin) =>
        services.AddScfdListingContentSources().AddSingleton<IPageFetcher>(new RobotsOrigin(origin));

    /// <summary>Declares a pipeline of OLX as an operator or an earlier setup does, its capture on.</summary>
    private static async Task<PipelineModel> DeclareAsync(SetupHost host, string url)
    {
        var sourceId = await host.ScalarAsync<Guid>("SELECT id FROM scfd.content_sources WHERE key = 'olx_uz_website'");

        return await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = sourceId, Name = "Own search", Scope = new() { Url = url },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), IsEnabled = true }],
        }));
    }

    private static Task<Result<PipelineModel>> UpdateAsync(SetupHost host, Guid pipelineId, string url, PipelineLimits? limits) =>
        host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.UpdatePipelineAsync(pipelineId, new()
        {
            Name = "Own search", Scope = new() { Url = url }, Limits = limits,
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), IsEnabled = false }],
        }));

    /// <summary>Refuses a filtered address as OLX's rules do, and leaves every other one to the origin.</summary>
    private sealed class RobotsOrigin(FakeOrigin origin) : IPageFetcher
    {
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default) =>
            request.Uri.Query.Contains("search", StringComparison.Ordinal)
                ? Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.RobotsDisallowed })
                : origin.FetchAsync(request, cancellationToken);
    }
}
