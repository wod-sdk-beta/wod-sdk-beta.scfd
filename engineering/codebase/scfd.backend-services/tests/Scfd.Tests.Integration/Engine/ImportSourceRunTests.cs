using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Integration.Engine;

/// <summary>An import source takes submitted listings and queues no run, by hand or by schedule.</summary>
public sealed class ImportSourceRunTests
{
    private static readonly ScheduleDeclaration Hourly = new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };

    [Theory]
    [InlineData(WorkType.Capture)]
    [InlineData(WorkType.PostPreviewCapture)]
    [InlineData(WorkType.Check)]
    public async Task ImportSource_ShouldRefuseAManualRun_AndQueueNothing(WorkType kind)
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        using var scope = host.Services.CreateScope();
        var pipeline = await DeclareAsync(scope, "mstar.uz/import");

        var started = await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline.Id, kind);

        started.Should().BeOfType<Result<RunModel>.Failure>().Subject.Error.Type.Should().Be(AppErrorType.Forbidden);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);
    }

    [Fact]
    public async Task ImportSource_ShouldKeepItsOwnRefusal_WhenThisHostHasNotLoadedIt()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        using var scope = host.Services.CreateScope();
        var pipeline = await DeclareAsync(scope, "mstar.uz/import", isLoaded: false);

        var started = await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline.Id);

        started.Should().BeOfType<Result<RunModel>.Failure>().Subject.Error.Message.Should().Contain("import source");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);
    }

    [Fact]
    public async Task ImportSource_ShouldQueueNoScheduledRun_WhileTheCollectionSourceOfTheSameSiteDoes()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        using var scope = host.Services.CreateScope();
        await DeclareAsync(scope, "mstar.uz/import", [Hourly]);
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        (await engine.QueueDueAsync()).Should().Be(0, "an import source has nothing to read");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);

        await DeclareAsync(scope, "mstar.uz", [Hourly]);

        (await engine.QueueDueAsync()).Should().Be(1, "the site's collection source reads as before");
    }

    private static async Task<PipelineModel> DeclareAsync(
        IServiceScope scope,
        string site,
        IReadOnlyList<ScheduleDeclaration>? schedules = null,
        bool isLoaded = true)
    {
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var host = site.Split('/')[0];
        var spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with
        {
            ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(host),
            Key = new ContentSourceKey($"{host.Replace('.', '_')}_{(site.Contains('/') ? "import" : "collection")}"),
            Url = new Uri($"https://{site}{(site.Contains('/') ? "" : "/")}"),
        };
        var declarer = isLoaded ? registry.Declarer(scope.ServiceProvider) : registry.Declarer();
        var source = EngineHost.Data(await declarer.DeclareContentSourceAsync(new() { Spec = spec }));

        return EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id, Name = "Fixture", Schedules = schedules ?? [],
        }));
    }
}
