using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using ScfdAdapters.Tests.Integration.Marketplace;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>OLX's <c>robots.txt</c> disallows filtered and sorted addresses, so no pipeline may start at one.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxStartAddressTests
{
    private const string Sorted = "?search%5Border%5D=created_at%3Adesc";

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

    private static void Compose(IServiceCollection services, FakeOrigin origin)
    {
        services.AddScfdListingContentSources().AddSingleton<IPageFetcher>(new RobotsOrigin(origin));
    }

    /// <summary>Declares a pipeline of OLX as an operator does, its capture on.</summary>
    private static async Task<PipelineModel> DeclareAsync(SetupHost host, string url)
    {
        var sourceId = await host.ScalarAsync<Guid>("SELECT id FROM scfd.content_sources WHERE key = 'olx_uz_website'");

        return await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = sourceId, Name = "Own search", Scope = new() { Url = url },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), IsEnabled = true }],
        }));
    }

    private static Task<Result<PipelineModel>> UpdateAsync(
        SetupHost host,
        Guid pipelineId,
        string url,
        PipelineLimits? limits)
    {
        return host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.UpdatePipelineAsync(pipelineId, new()
        {
            Name = "Own search", Scope = new() { Url = url }, Limits = limits,
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), IsEnabled = false }],
        }));
    }

    /// <summary>Refuses a filtered address as OLX's rules do, and leaves every other one to the origin.</summary>
    private sealed class RobotsOrigin(FakeOrigin origin) : IPageFetcher
    {
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            return request.Uri.Query.Contains("search", StringComparison.Ordinal)
                ? Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.RobotsDisallowed })
                : origin.FetchAsync(request, cancellationToken);
        }
    }
}
