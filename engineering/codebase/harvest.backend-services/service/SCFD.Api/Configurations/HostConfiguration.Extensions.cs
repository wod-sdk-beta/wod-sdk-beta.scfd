using SCFD.Infrastructure.Media.Services;
using SCFD.Infrastructure.Media.BackgroundServices;
using SCFD.Persistence.Media.Repositories;
using SCFD.Application.Media.Repositories;
using WoW.Two.Sdk.Beta.Be.Files.Client;
using WoW.Two.Sdk.Beta.Be.Foundation.Options;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Integrations;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Instagram;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Ocharo;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;

using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace SCFD.Api.Configurations;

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

    /// <summary>Registers the private event and listing sources over public Harvest.</summary>
    private static WebApplicationBuilder AddSources(this WebApplicationBuilder builder)
    {
        builder.Services.AddOcharoEventSources();
        builder.Services.AddHarvestListingSources();
        return builder;
    }

    /// <summary>Registers provider settings with the SDK's boot and deployment validation.</summary>
    private static WebApplicationBuilder AddProviderSettings(this WebApplicationBuilder builder)
    {
        builder.Services.AddHarvestIntegrations();
        builder.Services.AddValidatedSettings<HarvestIntegrationOptions>(builder.Configuration, "HarvestIntegrations", static _ => { });
        builder.Services.AddHarvestInstagram();
        builder.Services.AddValidatedSettings<InstagramOptions>(builder.Configuration, "HarvestInstagram", static _ => { });
        return builder;
    }

    /// <summary>Registers the source-management endpoints in the shared HTTP host.</summary>
    private static WebApplicationBuilder AddSourceControllers(this WebApplicationBuilder builder)
    {
        var infrastructure = typeof(SourceAssetWorker).Assembly;
        var sources = typeof(OcharoSourceRegistry).Assembly;

        builder.Services
            .AddMediator(options => options.ExceptionToResult = false, infrastructure, sources)
            .AddFluentValidatorsFromAssemblies(infrastructure, sources);
        builder.Services.AddControllers().AddApplicationPart(typeof(Program).Assembly);

        return builder;
    }

    /// <summary>Enables the private source asset worker when a Files service is configured.</summary>
    private static WebApplicationBuilder AddSourceAssets(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ISourceImagePolicyRepository, SourceImagePolicyStore>();
        var configuration = builder.Configuration.GetSection("HarvestAssets:Files");

        if (string.IsNullOrWhiteSpace(configuration["BaseAddress"]))
            return builder;

        builder.Services.AddFilesClient(options => configuration.Bind(options))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        builder.Services.AddSingleton<SourceMediaRules>();
        builder.Services.AddSingleton<ISourceAssetRepository, SourceAssetStore>();
        builder.Services.AddHostedService<SourceAssetWorker>();
        return builder;
    }
}
