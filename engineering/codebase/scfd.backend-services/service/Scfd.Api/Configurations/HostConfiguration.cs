using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoW.Two.Sdk.Beta.Be.Meta;

namespace Scfd.Api.Configurations;

/// <summary>Extends the host builder and the web application for startup wiring.</summary>
public static partial class HostConfiguration
{
    /// <summary>Configures the application builder (services).</summary>
    /// <param name="builder">The application builder.</param>
    /// <returns>The configured builder.</returns>
    public static WebApplicationBuilder Configure(this WebApplicationBuilder builder)
    {
        builder.AddProcessingModels();
        global::WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Configurations.HostConfiguration.Configure(builder, ServeConsole);
        builder.AddRentalTermsAi();
        builder.AddProcessingBudget();
        builder.AddPostTagsAi();
        builder.AddPostExtractionAi();
        builder.AddSubscriptionSelectors();
        builder.AddSubjects();
        builder.AddAiApiForOperators();
        builder.Services.AddScfdPostReprocessing();
        return builder.Configuration["Scfd:Sources:Audience"] switch
        {
            null or "internal" => builder.AddPostSources().AddProviderSettings().AddPostSourceAssets().AddPostSourceControllers(),
            "public" => builder.AddPublicCatalog(),
            _ => throw new InvalidOperationException("Scfd:Sources:Audience must be internal or public."),
        };
    }

    /// <summary>Runs startup tasks, then configures middleware and endpoints.</summary>
    /// <param name="app">The application.</param>
    /// <returns>The configured application.</returns>
    public static async Task<WebApplication> ConfigureAsync(this WebApplication app)
    {
        await global::WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Configurations.HostConfiguration.ConfigureAsync(app);
        await app.MigrateRentalTermsAiLocallyAsync(app.Lifetime.ApplicationStopping);
        await app.Services.ReconcileScfdPostSourceCatalogAsync(app.Lifetime.ApplicationStopping);
        await app.Services.ReconcileScfdPostSourceSectionsAsync(app.Lifetime.ApplicationStopping);
        await app.SeedPipelineStagesAsync(app.Lifetime.ApplicationStopping);
        app.MapAiApiForOperators();
        return app;
    }

    /// <summary>Serves the console the image builds into <c>wwwroot</c>: its files before routing and authentication,
    /// <c>index.html</c> for every other unmatched route, so a deep link reloads, and a JSON 404 for an unmatched
    /// <c>/api</c> route, never the page. Without a built console a page route answers 404. The console shows a post's
    /// images from the source's own host while SCFD's copy is pending, so no embedder policy blocks them.</summary>
    /// <param name="options">The SDK API defaults SCFD's hosting configures.</param>
    private static void ServeConsole(ApiDefaultsOptions options)
    {
        options.SpaHosting = static _ => { };
        options.EnableCrossOriginEmbedderPolicy = false;
    }
}
