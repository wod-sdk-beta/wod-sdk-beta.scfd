using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Composes a private named-source parser with the public fetching and web-step engine.</summary>
public static class ScfdWebBrokerServiceCollectionExtensions
{
    /// <summary>Registers one source adapter whose broker reads with its own reader alone: a page the reader cannot read is
    /// unrecognized, never handed to the generic family readers.</summary>
    /// <remarks>A reader that also implements <see cref="IChallengeDetector"/> joins the fetch's challenge chain behind the generic
    /// detector, so its source's own challenge page pauses the host instead of failing to parse.</remarks>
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
