using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Composes private source parsers over the public SCFD engine.</summary>
public static class OcharoServiceCollectionExtensions
{
    /// <summary>Registers Afisha's website broker, package and plan, the Ocharo filters, setup and the catalog.</summary>
    /// <remarks>Performs no I/O. Register an <see cref="OcharoRegisteredSources"/> singleton for another set.</remarks>
    public static IServiceCollection AddOcharoEventContentSources(this IServiceCollection services)
    {
        services.AddSourceErrorTexts();
        services.AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>(new ContentSourceKey(AfishaContentPackage.SourceKey));
        services.AddAfishaContentPackage();
        services.AddSingleton(AfishaPipelinePlan.Declaration);
        // Posts stored from sources this host does not collect keep their readers' rules.
        services.AddSingleton<IApplicationDeadlineMapper, CraftfairSourceAdapter>();
        services.AddSingleton<IApplicationDeadlineMapper, UzexpocentreSourceAdapter>();
        services.AddSingleton(InstagramMedia.SignedHosts);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, OcharoFashionFilter>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, OcharoRelevanceFilter>());
        // Setup refuses through these rules, in a composition without the host's mediator too.
        services.AddSingletonValidatorsFromAssemblies(typeof(OcharoServiceCollectionExtensions).Assembly);
        services.TryAddScoped(provider => new OcharoContentSourceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<EligibleContentSources>(), provider.GetRequiredService<IContentSourceModeService>(),
            provider.GetRequiredService<IPipelineScheduleService>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetServices<PipelinePlanDeclaration>(),
            provider.GetRequiredService<IValidator<OcharoSetupRequest>>(),
            provider.GetService<IContentSourceCatalogRecords>(), provider.GetService<OcharoRegisteredSources>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContentSourceCatalog, OcharoContentSourceCatalog>());
        return services;
    }
}
