using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Composes private marketplace sources over SCFD without subscribing them to the Ocharo event feed.</summary>
public static class MarketplaceServiceCollectionExtensions
{
    /// <summary>Registers OLX's website broker, package, plan and listing filter, setup and the site catalog.</summary>
    /// <remarks>Register a <see cref="MarketplaceRegisteredSites"/> singleton to compose another set.</remarks>
    public static IServiceCollection AddScfdListingContentSources(this IServiceCollection services)
    {
        services.AddUtcClock();
        services.AddSourceErrorTexts();
        services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(new ContentSourceKey(OlxConstants.SourceKey));
        services.AddOlxContentPackage();
        services.AddSingleton(OlxPipelinePlan.Declaration);
        services.AddErrorTexts(typeof(OlxSourceAdapter).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, MarketplaceListingFilter>());
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsProcessor>(RentalTermsProcessor.ProcessorKey);
        services.AddOptions<RentalTermsOptions>();
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsV2Processor>(RentalTermsDefinition.ProcessorKey);
        services.TryAddScoped(provider => new MarketplaceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<EligibleContentSources>(), provider.GetRequiredService<IContentSourceModeService>(),
            provider.GetRequiredService<IPipelineScheduleService>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetServices<PipelinePlanDeclaration>(),
            provider.GetService<IContentSourceCatalogRecords>(), provider.GetService<MarketplaceRegisteredSites>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContentSourceCatalog, MarketplaceContentSourceCatalog>());
        // The importer refuses through these rules, in a composition without the host's mediator too.
        services.AddSingletonValidatorsFromAssemblies(typeof(MarketplaceServiceCollectionExtensions).Assembly);
        services.TryAddScoped<MarketplaceListingImporter>();
        return services;
    }
}
