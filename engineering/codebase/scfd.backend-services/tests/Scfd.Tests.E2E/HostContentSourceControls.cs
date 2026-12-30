using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.E2E;

/// <summary>Switches a source's run controls through the host's own services, never the store.</summary>
internal static class HostContentSourceControls
{
    /// <summary>Sets how a model may process a source's posts, as a source setup does.</summary>
    /// <param name="host">The host's services.</param>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="mode">The mode.</param>
    public static async Task SetModelProcessingAsync(
        this IServiceProvider host,
        Guid contentSourceId,
        ModelProcessingModeType mode)
    {
        await using var scope = host.CreateAsyncScope();

        (await scope.ServiceProvider.GetRequiredService<IContentSourceModeService>().UpdateModelProcessingModeAsync(contentSourceId, mode))
            .Should().BeOfType<Result.Success>();
    }
}
