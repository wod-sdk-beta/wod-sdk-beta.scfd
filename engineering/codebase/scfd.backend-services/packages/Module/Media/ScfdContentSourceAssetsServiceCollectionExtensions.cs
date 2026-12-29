using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Options;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Registers the copying of the sources' images to Files.</summary>
public static class ScfdContentSourceAssetsServiceCollectionExtensions
{
    /// <summary>Opts into the worker that copies post images and site icons to Files while the engine is on.</summary>
    /// <remarks>Needs the module with fetching and Files; described in <c>Media/media.md</c>.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdContentSourceAssetWorker(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ContentSourceMediaRules>();
        services.TryAddSingleton<IContentSourceAssetRepository, PostgresContentSourceAssetRepository>();
        services.AddValidatedOptions<ContentSourceAssetWorkerOptions>(null, rules => rules
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.ScanInterval), "range", options => options.ScanInterval > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.IdleDelay), "range", options => options.IdleDelay > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.FailureDelay), "range", options => options.FailureDelay > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.CopyDeadline), "range", options => options.CopyDeadline > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.RejectedWait), "range", options => options.RejectedWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.RefusedWait), "range", options => options.RefusedWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.FetchRetryWait), "range", options => options.FetchRetryWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.FilesDeclinedWait), "range", options => options.FilesDeclinedWait > TimeSpan.Zero, "must be greater than zero"));
        services.AddHostedService<ContentSourceAssetWorker>();
        return services;
    }
}
