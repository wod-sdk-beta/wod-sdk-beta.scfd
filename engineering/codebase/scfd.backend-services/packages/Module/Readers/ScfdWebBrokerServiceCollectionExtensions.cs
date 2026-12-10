using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Composes a private named-source parser with the public fetching and web-step engine.</summary>
public static class ScfdWebBrokerServiceCollectionExtensions
{
    /// <summary>Registers a source adapter whose broker reads with its own reader alone.</summary>
    /// <remarks>Implement <see cref="IChallengeDetector"/> on the reader to add its own challenge pages.</remarks>
    public static IServiceCollection AddScfdWebBroker<TAdapter, TReader>(this IServiceCollection services)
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
