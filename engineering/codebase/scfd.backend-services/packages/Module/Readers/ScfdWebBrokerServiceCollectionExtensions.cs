using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Composes a private named-source parser with the public fetching and web-step engine.</summary>
public static class ScfdWebBrokerServiceCollectionExtensions
{
    /// <summary>Registers a source adapter whose broker reads with its own reader alone, for one source.</summary>
    /// <remarks>Implement <see cref="IChallengeDetector"/> on the reader to add its own challenge pages.</remarks>
    /// <param name="services">The host's services.</param>
    /// <param name="contentSourceKey">The key of the source the adapter serves.</param>
    public static IServiceCollection AddScfdWebBroker<TAdapter, TReader>(this IServiceCollection services, ContentSourceKey contentSourceKey)
        where TAdapter : class, ISourceAdapter
        where TReader : class, ICaptureReader
    {
        return services.AddWebBroker<TAdapter, TReader>()
                .AddSingleton(provider => new SourceReaderBinding(provider.GetRequiredService<TAdapter>(), contentSourceKey));
    }

    /// <summary>Registers such an adapter for every source of a read method it can read and no binding names.</summary>
    /// <remarks>Implement <see cref="IChallengeDetector"/> on the reader to add its own challenge pages.</remarks>
    /// <param name="services">The host's services.</param>
    /// <param name="readMethod">The read method the adapter serves on purpose.</param>
    public static IServiceCollection AddScfdWebBroker<TAdapter, TReader>(this IServiceCollection services, ContentSourceReadMethod readMethod)
        where TAdapter : class, ISourceAdapter
        where TReader : class, ICaptureReader
    {
        return services.AddWebBroker<TAdapter, TReader>()
                .AddSingleton(provider => new SourceReaderBinding(provider.GetRequiredService<TAdapter>(), readMethod));
    }

    private static IServiceCollection AddWebBroker<TAdapter, TReader>(this IServiceCollection services)
        where TAdapter : class, ISourceAdapter
        where TReader : class, ICaptureReader
    {
        services.TryAddSingleton<TAdapter>();
        services.TryAddSingleton<TReader>();
        services.AddSingleton<ISourceAdapter>(provider => provider.GetRequiredService<TAdapter>());
        if (typeof(IChallengeDetector).IsAssignableFrom(typeof(TReader)))
            services.AddChallengeDetector(typeof(TReader));
        foreach (string step in new[] { "enumerate", "detail", "check" })
        {
            services.AddSingleton<IStepBroker>(provider => new GenericStepBroker(
                provider.GetRequiredService<TAdapter>().Key,
                step,
                provider.GetRequiredService<IPageFetcher>(),
                [provider.GetRequiredService<TReader>()]));
        }

        return services;
    }
}
