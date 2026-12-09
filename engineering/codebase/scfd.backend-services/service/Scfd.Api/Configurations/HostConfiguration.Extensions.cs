using Scfd.Infrastructure.Media.Services;
using Scfd.Infrastructure.Media.Settings;
using Scfd.Infrastructure.Media.BackgroundServices;
using Scfd.Persistence.Media.Repositories;
using Scfd.Application.Media.Repositories;
using WoW.Two.Sdk.Beta.Be.Files.Client;
using WoW.Two.Sdk.Beta.Be.Foundation.Options;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Integrations;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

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

    /// <summary>Registers the private event and listing sources over public SCFD: Afisha's website (Ocharo) and OLX's website (Haven)
    /// only, until they run cleanly for a week. The other readers stay in the solution and are registered again where
    /// <c>OcharoPostSourceRegistry</c> and <c>MarketplaceRegisteredSites</c> say.</summary>
    private static WebApplicationBuilder AddPostSources(this WebApplicationBuilder builder)
    {
        builder.Services.AddOcharoEventPostSources();
        builder.Services.AddScfdListingPostSources();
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
    private static WebApplicationBuilder AddPostSourceControllers(this WebApplicationBuilder builder)
    {
        var infrastructure = typeof(PostSourceAssetWorker).Assembly;
        var sources = typeof(OcharoPostSourceRegistry).Assembly;

        builder.Services
            .AddMediator(options => options.ExceptionToResult = false, infrastructure, sources)
            .AddFluentValidatorsFromAssemblies(infrastructure, sources);
        builder.Services.AddControllers().AddApplicationPart(typeof(Program).Assembly);

        return builder;
    }

    /// <summary>Enables the private source asset worker when a Files service is configured.</summary>
    /// <remarks>The worker's configured delays and deadline must be positive.</remarks>
    private static WebApplicationBuilder AddPostSourceAssets(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IPostSourceImagePolicyRepository, PostgresPostSourceImagePolicyRepository>();
        var configuration = builder.Configuration.GetSection("Scfd:Assets:Files");

        if (string.IsNullOrWhiteSpace(configuration["BaseAddress"]))
            return builder;

        builder.Services.AddFilesClient(options => configuration.Bind(options))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        builder.Services.AddSingleton<PostSourceMediaRules>();
        builder.Services.AddValidatedOptions<PostSourceAssetWorkerOptions>(null, rules => rules
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.ScanInterval), "range", options => options.ScanInterval > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.IdleDelay), "range", options => options.IdleDelay > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.FailureDelay), "range", options => options.FailureDelay > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.CopyDeadline), "range", options => options.CopyDeadline > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.RejectedWait), "range", options => options.RejectedWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.RefusedWait), "range", options => options.RefusedWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.FetchRetryWait), "range", options => options.FetchRetryWait > TimeSpan.Zero, "must be greater than zero")
            .ValidateSetting(nameof(PostSourceAssetWorkerOptions.FilesDeclinedWait), "range", options => options.FilesDeclinedWait > TimeSpan.Zero, "must be greater than zero"));
        builder.Services.AddSingleton<IPostSourceAssetRepository, PostgresPostSourceAssetRepository>();
        builder.Services.AddHostedService<PostSourceAssetWorker>();
        return builder;
    }
}
