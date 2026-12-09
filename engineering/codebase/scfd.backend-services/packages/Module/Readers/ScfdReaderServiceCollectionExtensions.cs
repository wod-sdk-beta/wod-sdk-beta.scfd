using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Registers the public family readers and the generic direct-fetch adapters.</summary>
public static class ScfdReaderServiceCollectionExtensions
{
    /// <summary>Registers sitemap, feed, calendar, JSON-LD event and plain-page readers in precedence order.</summary>
    /// <param name="services">The host's services; fetching is registered separately.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdReaders(this IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, SitemapCaptureReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, FeedCaptureReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, IcsCaptureReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, JsonLdEventReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, PageCaptureReader>());
        foreach (var family in new[] { PostSourceFamily.Site, PostSourceFamily.Structured, PostSourceFamily.Page, PostSourceFamily.Feed, PostSourceFamily.Link })
        {
            var adapter = new GenericSourceAdapter(family);
            // Generic fallbacks precede named adapters even when a hosting-startup plugin registered first.
            services.Insert(0, ServiceDescriptor.Singleton<ISourceAdapter>(adapter));
            foreach (var step in new[] { "enumerate", "detail", "check" })
                services.AddScoped<IStepBroker>(provider => new GenericStepBroker(adapter.Key, step,
                    provider.GetRequiredService<IPageFetcher>(), provider.GetServices<ICaptureReader>()));
        }

        return services;
    }
}
