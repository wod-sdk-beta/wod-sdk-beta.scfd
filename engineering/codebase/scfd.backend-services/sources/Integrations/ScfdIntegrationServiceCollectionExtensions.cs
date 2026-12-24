using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Captcha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Proxy;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Routing;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Sessions;
using WoD.Sdk.Beta.Be.Http.Safety;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Integrations;

/// <summary>Registers private integrations explicitly after the generic engine's fetching services.</summary>
public static class ScfdIntegrationServiceCollectionExtensions
{
    /// <summary>Registers configurable route/session and CAPTCHA clients; all settings start disabled.</summary>
    public static OptionsBuilder<ScfdIntegrationOptions> AddScfdIntegrations(
        this IServiceCollection services,
        Action<ScfdIntegrationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        OptionsBuilder<ScfdIntegrationOptions> options = services.AddOptions<ScfdIntegrationOptions>()
            .PostConfigure(settings => settings.LoadProxyProfiles())
            .Validate(settings => settings.HasValidProxyConfiguration(),
                "Scfd:Integrations requires valid, unambiguous proxy profiles and route references.");
        if (configure is not null)
            options.Configure(configure);
        services.AddHttpClient(TwoCaptchaSolver.ProviderClientName, client => client.Timeout = TimeSpan.FromSeconds(30))
            .AddSafeOutboundHttp();
        services.TryAddSingleton<AccountSessionPool>();
        services.TryAddSingleton<IOutboundAddressResolver, SystemOutboundAddressResolver>();
        services.TryAddSingleton<IProxyHttpClientFactory, GuardedProxyClientFactory>();
        services.AddOutboundProxyBroker();
        services.TryAddSingleton<ICaptchaSolver, TwoCaptchaSolver>();
        services.Replace(ServiceDescriptor.Singleton<IFetchTransportFactory, ConfiguredFetchTransportFactory>());
        return options;
    }
}
