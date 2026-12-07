using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Domtut;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Hata;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realting;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realt24;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Immo;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Etagi;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uybor;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Composes private marketplace sources over SCFD without subscribing them to the Ocharo event feed.</summary>
public static class MarketplaceServiceCollectionExtensions
{
    /// <summary>Registers marketplace readers, the listing delivery filter, the profile provisioner and the site catalog
    /// (<see cref="MarketplacePostSourceCatalog"/>).</summary>
    public static IServiceCollection AddScfdListingPostSources(this IServiceCollection services)
    {
        services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>();
        services.AddScfdWebBroker<BirBirSourceAdapter, BirBirCaptureReader>();
        services.AddScfdWebBroker<DomtutSourceAdapter, DomtutCaptureReader>();
        services.AddScfdWebBroker<HataSourceAdapter, HataCaptureReader>();
        services.AddScfdWebBroker<RealtingSourceAdapter, RealtingCaptureReader>();
        services.AddScfdWebBroker<Realt24SourceAdapter, Realt24CaptureReader>();
        services.AddScfdWebBroker<SalomUySourceAdapter, SalomUyCaptureReader>();
        services.AddScfdWebBroker<ImmoSourceAdapter, ImmoCaptureReader>();
        services.AddScfdWebBroker<EtagiSourceAdapter, EtagiCaptureReader>();
        services.AddScfdWebBroker<UyborSourceAdapter, UyborCaptureReader>();
        services.AddScfdWebBroker<JoymeeSourceAdapter, JoymeeCaptureReader>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, MarketplaceListingFilter>());
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsProcessor>(RentalTermsProcessor.ProcessorKey);
        services.AddOptions<RentalTermsOptions>();
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsV2Processor>(RentalTermsDefinition.ProcessorKey);
        services.TryAddScoped(provider => new MarketplaceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IPostSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IPostSourceCatalogRecords>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IPostSourceCatalog, MarketplacePostSourceCatalog>());
        services.TryAddScoped<MarketplaceListingImporter>();
        return services;
    }
}
