using Scfd.Infrastructure.Media.Handlers;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace Scfd.Api.Configurations;

public static partial class HostConfiguration
{
    /// <summary>Hosts the approved public source catalog without private provider integrations.</summary>
    private static WebApplicationBuilder AddPublicCatalog(this WebApplicationBuilder builder)
    {
        builder.Services.AddControllers().ConfigureApplicationPartManager(manager =>
        {
            var hostAssembly = typeof(Program).Assembly.GetName().Name;
            foreach (var part in manager.ApplicationParts.Where(part => part.Name == hostAssembly).ToArray())
                manager.ApplicationParts.Remove(part);
        });
        return builder;
    }

    /// <summary>Registers only Afisha's (Ocharo) and OLX's (Haven) websites as private sources.</summary>
    private static WebApplicationBuilder AddContentSources(this WebApplicationBuilder builder)
    {
        builder.Services.AddOcharoEventContentSources();
        builder.Services.AddScfdListingContentSources();
        return builder;
    }

    /// <summary>Registers provider settings with the SDK's boot and deployment validation.</summary>
    private static WebApplicationBuilder AddProviderSettings(this WebApplicationBuilder builder)
    {
        builder.Services.AddScfdIntegrations();
        builder.Services.AddValidatedSettings<ScfdIntegrationOptions>(builder.Configuration, "Scfd:Integrations", static _ => { });
        return builder;
    }

    /// <summary>Registers the source-management endpoints in the shared HTTP host.</summary>
    private static WebApplicationBuilder AddContentSourceControllers(this WebApplicationBuilder builder)
    {
        var infrastructure = typeof(ReadContentSourceAssetQueryHandler).Assembly;
        var sources = typeof(OcharoContentSourceRegistry).Assembly;

        builder.Services
            .AddMediator(infrastructure, sources)
            .AddSingletonValidatorsFromAssemblies(infrastructure, sources)
            .AddErrorTexts(infrastructure, sources);
        builder.Services.AddControllers().AddApplicationPart(typeof(Program).Assembly);

        return builder;
    }

    /// <summary>Enables the source asset worker when a Files service is configured.</summary>
    private static WebApplicationBuilder AddContentSourceAssets(this WebApplicationBuilder builder)
    {
        if (!string.IsNullOrWhiteSpace(builder.Configuration["Scfd:Assets:Files:BaseAddress"]))
            builder.Services.AddScfdContentSourceAssetWorker();

        return builder;
    }
}
