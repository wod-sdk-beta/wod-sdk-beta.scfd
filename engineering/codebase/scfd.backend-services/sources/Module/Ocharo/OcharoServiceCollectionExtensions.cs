using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Anons;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Caex;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Craftfair;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Composes private source parsers over the public SCFD engine.</summary>
public static class OcharoServiceCollectionExtensions
{
    /// <summary>Registers source brokers and the Ocharo delivery filters, <c>ocharo-fashion-v1</c> (rules) and
    /// <c>ocharo-relevance-v1</c> (rules plus the model's <c>type:event</c> and <c>domain:style-fashion</c> tags),
    /// the provisioner and the publisher catalog (<see cref="OcharoPostSourceCatalog"/>); registration performs no
    /// I/O.</summary>
    public static IServiceCollection AddOcharoEventPostSources(this IServiceCollection services)
    {
        services.AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>();
        services.AddScfdWebBroker<AnonsSourceAdapter, AnonsCaptureReader>();
        services.AddScfdWebBroker<CraftfairSourceAdapter, CraftfairCaptureReader>();
        services.AddScfdWebBroker<CaexSourceAdapter, CaexCaptureReader>();
        services.AddScfdWebBroker<UzexpocentreSourceAdapter, UzexpocentreCaptureReader>();
        services.AddScfdWebBroker<TelegramSourceAdapter, TelegramPreviewCaptureReader>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, OcharoFashionFilter>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, OcharoRelevanceFilter>());
        services.TryAddScoped(provider => new OcharoPostSourceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IPostSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IPostSourceCatalogRecords>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IPostSourceCatalog, OcharoPostSourceCatalog>());
        return services;
    }
}
