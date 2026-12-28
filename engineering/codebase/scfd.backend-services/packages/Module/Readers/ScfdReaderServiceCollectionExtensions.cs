using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Registers the public readers and the generic direct-fetch adapters, and binds the latter on request.</summary>
public static class ScfdReaderServiceCollectionExtensions
{
    private static readonly string[] Steps = ["enumerate", "detail", "check"];

    // One adapter for a read method, so binding the method twice states the same binding.
    private static readonly GenericSourceAdapter[] Adapters =
        [new(ContentSourceReadMethod.Sitemap), new(ContentSourceReadMethod.Page), new(ContentSourceReadMethod.Feed)];

    /// <summary>Registers the sitemap, feed, calendar, JSON-LD event and plain-page readers.</summary>
    /// <remarks>The generic adapters serve no source until <see cref="BindGenericReaders"/> names their method.</remarks>
    /// <param name="services">The host's services; fetching is registered separately.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdReaders(this IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, SitemapCaptureReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, FeedCaptureReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, IcsCaptureReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, JsonLdEventReader>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ICaptureReader, PageCaptureReader>());
        foreach (var adapter in Adapters)
        {
            services.AddSingleton<ISourceAdapter>(adapter);
            foreach (var step in Steps)
                services.AddScoped<IStepBroker>(provider => new GenericStepBroker(adapter.Key, step,
                    provider.GetRequiredService<IPageFetcher>(), provider.GetServices<ICaptureReader>()));
        }

        return services;
    }

    /// <summary>Binds the generic web readers to the websites of these read methods that no other binding names.</summary>
    /// <param name="services">The host's services, with <see cref="AddScfdReaders"/> applied.</param>
    /// <param name="readMethods">The read methods the host leaves to the generic readers on purpose.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection BindGenericReaders(this IServiceCollection services, params ContentSourceReadMethod[] readMethods)
    {
        foreach (var readMethod in readMethods)
            services.AddSingleton(new SourceReaderBinding(Array.Find(Adapters, adapter => adapter.ReadMethod == readMethod)
                ?? throw new ArgumentOutOfRangeException(nameof(readMethods), readMethod, "No generic reader reads by this method."), readMethod));

        return services;
    }
}
