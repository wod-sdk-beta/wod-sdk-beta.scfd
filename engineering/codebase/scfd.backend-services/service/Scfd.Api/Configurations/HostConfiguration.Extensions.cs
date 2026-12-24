using Scfd.Infrastructure.Media.Services;
using Scfd.Infrastructure.Media.Settings;
using Scfd.Infrastructure.Media.BackgroundServices;
using Scfd.Persistence.Media.Repositories;
using Scfd.Application.Media.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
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
        // The packages load beside their readers, so a host without a reader shows no source of it as available.
        builder.Services.AddOlxContentPackage().AddAfishaContentPackage();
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
        var infrastructure = typeof(ContentSourceAssetWorker).Assembly;
        var sources = typeof(OcharoContentSourceRegistry).Assembly;

        builder.Services
            .AddMediator(options => options.ExceptionToResult = false, infrastructure, sources)
            .AddFluentValidatorsFromAssemblies(infrastructure, sources);
        builder.Services.AddControllers().AddApplicationPart(typeof(Program).Assembly);

        return builder;
    }

    /// <summary>Enables the private source asset worker when a Files service is configured.</summary>
    /// <remarks>The worker's delays and deadline must be positive.</remarks>
    private static WebApplicationBuilder AddContentSourceAssets(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IContentSourceImagePolicyRepository, PostgresContentSourceImagePolicyRepository>();
        var configuration = builder.Configuration.GetSection("Scfd:Assets:Files");

        if (string.IsNullOrWhiteSpace(configuration["BaseAddress"]))
            return builder;

        builder.Services.AddUtcClock();
        builder.Services.AddSingleton<ContentSourceMediaRules>();
        builder.Services.AddValidatedOptions<ContentSourceAssetWorkerOptions>(null, rules => rules
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.ScanInterval), "range", options => options.ScanInterval > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.IdleDelay), "range", options => options.IdleDelay > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.FailureDelay), "range", options => options.FailureDelay > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.CopyDeadline), "range", options => options.CopyDeadline > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.RejectedWait), "range", options => options.RejectedWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.RefusedWait), "range", options => options.RefusedWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.FetchRetryWait), "range", options => options.FetchRetryWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(ContentSourceAssetWorkerOptions.FilesDeclinedWait), "range", options => options.FilesDeclinedWait > TimeSpan.Zero, "must be greater than zero"));
        builder.Services.AddSingleton<IContentSourceAssetRepository, PostgresContentSourceAssetRepository>();
        builder.Services.AddHostedService<ContentSourceAssetWorker>();
        return builder;
    }
}
