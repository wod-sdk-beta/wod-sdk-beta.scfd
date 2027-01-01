using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>A queued run records what its pipeline's declared target selects.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxRunSelectionTests
{
    [Fact]
    public async Task Run_ShouldHoldItsTargetsSelection_WhenAPlanDeclaredItsPipeline()
    {
        await using var host = await StartAsync();
        var planned = await PlannedAsync(host);

        var run = await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(planned.Id));

        (await FrozenAsync(host, run.Id)).Selection.Should().Be(
            OlxPipelinePlan.Declaration.Targets.Single(target => target.Key == OlxPipelinePlan.ApartmentsRent).Selection);
    }

    [Fact]
    public async Task Run_ShouldHoldNoSelection_WhenNoPlanDeclaredItsPipeline()
    {
        await using var host = await StartAsync();
        var planned = await PlannedAsync(host);
        var declared = await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = planned.ContentSourceId, Scope = new() { Url = "https://www.olx.uz/nedvizhimost/garazhi-stoyanki/tashkent/" },
        }));

        var run = await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(declared.Id));

        (await FrozenAsync(host, run.Id)).Selection.Should().BeNull();
    }

    private static async Task<SetupHost> StartAsync()
    {
        return await SetupHost.StartAsync(SetupHost.NewClock(),
            services => services.AddScfdListingContentSources());
    }

    private static async Task<PipelineModel> PlannedAsync(SetupHost host)
    {
        return (await host.ValueAsync<IRegistrationBroker, IReadOnlyList<PipelineModel>>(registry => registry.GetAllPipelinesAsync()))
            .Single(row => row.TargetKey == OlxPipelinePlan.ApartmentsRent);
    }

    private static async Task<FrozenRun> FrozenAsync(SetupHost host, Guid runId)
    {
        return JsonSerializer.Deserialize<FrozenRun>(
            await host.ScalarAsync<string>($"SELECT frozen::text FROM scfd.runs WHERE id = '{runId}'"), JsonOptionsConstants.Default)!;
    }
}
