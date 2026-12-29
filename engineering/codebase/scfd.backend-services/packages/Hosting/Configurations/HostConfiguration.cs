using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Console;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Observability.Logging;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources;
using WoD.Sdk.Beta.Be.Foundation.Options;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Caching.Postgres;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Configuration;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Identity.Bff;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;

/// <summary>Extends the host builder and the web application for startup wiring.</summary>
public static partial class HostConfiguration
{
    /// <summary>Holds how every start refusal of SCFD begins; it names settings, migrations and types only.</summary>
    private const string RefusalStart = "SCFD ";

    /// <summary>Binds <c>Scfd:Sources</c>, so the boot and <c>config check</c> refuse an unknown audience.</summary>
    private static WebApplicationBuilder AddSourcesSettings(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedSettings<ScfdSourcesSettings>(builder.Configuration, ScfdSourcesSettings.SectionName,
            rules => rules.ValidateSetting(nameof(ScfdSourcesSettings.Audience), "allowed",
                settings => Enum.IsDefined(settings.Audience), "must be internal or public"));
        return builder;
    }

    /// <summary>Refuses an unknown audience before the store changes; the start's own validation comes after.</summary>
    private static void RequireSourcesSettings(this WebApplication app) =>
        _ = app.Services.GetRequiredService<IOptions<ScfdSourcesSettings>>().Value;

    /// <summary>Configures the application builder (services).</summary>
    /// <param name="builder">The web application builder to configure.</param>
    /// <param name="defaults">Optional SDK API defaults applied after SCFD's own, such as <c>SpaHosting</c>.</param>
    public static WebApplicationBuilder Configure(this WebApplicationBuilder builder, Action<ApiDefaultsOptions>? defaults = null)
    {
        // Lay the SDK boot floor first; it reads appsettings.Target.json and, locally, appsettings.Local.json.
        builder.AddApiDefaults(options =>
        {
            options.ServiceName = "scfd";
            options.EnableOtlpExporters = false;
            options.EnableHttpsRedirection = !builder.Environment.IsDevelopment();
            options.TrustProxiesFrom(builder.Configuration.GetSection("Deployment"));
            defaults?.Invoke(options);
        });
        // After the defaults, which register the logger factory this wraps.
        builder.KeepExceptionMessagesOut(RefusalStart);

        builder.Services
            .AddMediator(typeof(ScfdModuleAssembly).Assembly)
            .AddFluentValidatorsFromAssemblies(typeof(ScfdModuleAssembly).Assembly)
            .AddMediatorValidatingInterceptor();

        // The console's live run feed; the host that serves the console is the one that pushes it.
        builder.Services.AddScfdRunHub();

        return builder
            .AddSourcesSettings()
            .AddScfdModule()
            .AddConsoleIdentity()
            .AddScfdAccess()
            .AddControllers();
    }

    /// <summary>Brings the store up, then configures middleware and endpoints.</summary>
    /// <param name="app">The built web application to configure.</param>
    public static async Task<WebApplication> ConfigureAsync(this WebApplication app)
    {
        app.RequireSourcesSettings();
        var consoleIdentity = app.Services.GetRequiredService<IOptions<ScfdConsoleOptions>>().Value.IsIdentityEnabled;
        if (app.Configuration.IsDeployed())
        {
            await app.Services.VerifyMigrationLevelsOnStartupAsync(app.Lifetime.ApplicationStopping);
            await app.Services.VerifyScfdStoreAsync(app.Lifetime.ApplicationStopping);
        }
        else
        {
            await app.Services.MigrateScfdOnStartupAsync("startup", app.Lifetime.ApplicationStopping);
            if (consoleIdentity)
            {
                var cache = app.Services.GetRequiredService<IMigrationSetRegistry>()
                    .GetRunner(PostgresDistributedCacheConstants.MigrationSetName);
                (await cache.ApplyPendingAsync("startup", app.Lifetime.ApplicationStopping)).ValueOrThrow();
            }
        }
        var serviceAccess = app.Services.GetRequiredService<IOptions<ScfdServiceAccessOptions>>().Value.Enabled;

        app.UseApiDefaults(access =>
        {
            if (consoleIdentity)
            {
                access.UseIdentityBff();
                return;
            }

            access.UseAuthentication();
            if (!serviceAccess)
                access.UseApiKeyAccessGate();
            access.UseAuthorization();
        });
        if (consoleIdentity)
            app.MapIdentityBffEndpoints();
        app.MapControllers().RequireAuthorization(AccessPolicies.AnyCaller);
        app.MapScfdRunHub();

        return app;
    }
}
