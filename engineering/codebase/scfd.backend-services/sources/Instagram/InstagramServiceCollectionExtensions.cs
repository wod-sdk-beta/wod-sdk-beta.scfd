using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Integrations.Instagram;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Registers the private official-API adapter; registration performs no network calls.</summary>
public static class InstagramServiceCollectionExtensions
{
    /// <summary>Registers an isolated Meta client and source broker; only saved, explicit runs collect posts.</summary>
    /// <param name="services">The host services.</param>
    public static OptionsBuilder<InstagramOptions> AddScfdInstagram(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<InstagramQuotaState>();
        services.TryAddTransient<InstagramQuotaHandler>();
        services.AddInstagramIntegration(provider => new InstagramAccessTokenService(provider.GetRequiredService<IOptionsMonitor<InstagramOptions>>()))
            .AddHttpMessageHandler<InstagramQuotaHandler>();
        services.AddOptions<InstagramIntegrationOptions>().Configure<IOptions<InstagramOptions>>((target, source) =>
        {
            // Unconfigured connections must not prevent unrelated registries from starting.
            InstagramOptions configured = InstagramConfiguration.IsValid(source.Value) ? source.Value : new();
            target.BaseAddress = new Uri(configured.BaseAddress);
        });
        services.TryAddTransient<IInstagramMediaBroker, InstagramMediaBroker>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISourceAdapter, InstagramSourceAdapter>());
        services.AddSingleton(provider => new SourceReaderBinding(
            provider.GetServices<ISourceAdapter>().OfType<InstagramSourceAdapter>().Single(), ContentSourceReadMethod.Api));
        services.TryAddEnumerable(ServiceDescriptor.Transient<IStepBroker, InstagramStepBroker>());
        services.AddSingleton(InstagramMedia.SignedHosts);
        return services.AddOptions<InstagramOptions>();
    }
}
