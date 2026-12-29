using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Enums;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Web.Compression;

namespace Scfd.Api.Configurations;

/// <summary>Extends the host builder and the web application for startup wiring.</summary>
public static partial class HostConfiguration
{
    /// <summary>Configures the application builder (services).</summary>
    /// <param name="builder">The application builder.</param>
    /// <returns>The configured builder.</returns>
    public static WebApplicationBuilder Configure(this WebApplicationBuilder builder)
    {
        global::WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations.HostConfiguration.Configure(builder, ServeConsole);
        // After the shared configuration, which adds the target and local settings files.
        builder.AddProcessingModels();
        builder.AddRentalTermsAi();
        builder.AddProcessingBudget();
        builder.AddPostTagsAi();
        builder.AddPostExtractionAi();
        builder.Services.AddScfdSubscriptionOperations();
        builder.AddSubjects();
        builder.AddAiApiForOperators();
        builder.Services.AddScfdPostReprocessing();
        builder.Services.AddOptions<ScfdContentSourceOptions>().BindConfiguration(ScfdContentSourceOptions.SectionName)
            .Validate(options => Enum.IsDefined(options.DefaultModelProcessingMode), "Scfd:ContentSources:DefaultModelProcessingMode must be Off, Manual or Auto.")
            .ValidateOnStart();
        // An unknown audience composes the public host; `config check` reports it and the boot refuses it.
        if (ScfdSourcesSettings.ReadAudience(builder.Configuration) is not ContentSourceAudienceType.Internal)
            return builder.AddPublicCatalog();

        // A choice of this host for its whole container; no registration of a source or a package makes it.
        builder.Services.Configure<MediatorOptions>(options => options.ExceptionToResult = false);
        return builder.AddContentSources().AddProviderSettings().AddContentSourceAssets().AddContentSourceControllers();
    }

    /// <summary>Runs startup tasks, then configures middleware and endpoints.</summary>
    /// <param name="app">The application.</param>
    /// <returns>The configured application.</returns>
    public static async Task<WebApplication> ConfigureAsync(this WebApplication app)
    {
        // Before the pipeline that serves the console: the image holds .br and .gz copies of its files.
        app.UsePrecompressedStaticFiles();
        await global::WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations.HostConfiguration.ConfigureAsync(app);
        await app.MigrateRentalTermsAiLocallyAsync(app.Lifetime.ApplicationStopping);
        // A failed sync stops startup here; the sync logged its own terminal event, so this message carries no error text.
        if (await app.Services.SyncScfdContentPackagesAsync(app.Lifetime.ApplicationStopping)
            is not Result<ContentPackageSyncSummary>.Success { Value: var synced })
            throw new InvalidOperationException("SCFD stopped its start before the catalog and pipeline steps: the content package sync failed, as its event says.");

        await app.Services.ReconcileScfdContentSourceCatalogAsync(synced.AcceptedContentSourceIds, app.Lifetime.ApplicationStopping);
        await app.SeedPipelineStagesAsync(synced.AcceptedContentSourceIds, app.Lifetime.ApplicationStopping);
        app.MapAiApiForOperators();
        return app;
    }

    /// <summary>Serves the console built into <c>wwwroot</c>, with an <c>index.html</c> fallback.</summary>
    /// <param name="options">The SDK API defaults SCFD's hosting configures.</param>
    private static void ServeConsole(ApiDefaultsOptions options)
    {
        options.SpaHosting = static _ => { };
        options.EnableCrossOriginEmbedderPolicy = false;
    }
}
