using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Data.EntityFrameworkCore.Audit;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Options;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Observability.HealthChecks;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module;

/// <summary>Registers the in-process SCFD module (Form 1).</summary>
public static class ScfdModuleServiceCollectionExtensions
{
    /// <summary>Registers the module's store on its own keyed Npgsql data source, its migration set
    /// (<see cref="ScfdModuleConstants.MigrationSetName"/>, history in <c>scfd_migration_history</c>, moved from the former set
    /// <see cref="ScfdModuleConstants.FormerMigrationSetName"/>'s on its first run), the store's
    /// readiness check and <see cref="IRegistrationBroker"/>.</summary>
    /// <remarks>Nothing it registers is unkeyed infrastructure, so it sits beside a host's own database and migrator. Call
    /// <c>MigrateScfdOnStartupAsync</c> before serving.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The options builder, through which the host sets the connection string; it is read on first use.</returns>
    public static OptionsBuilder<ScfdModuleOptions> AddScfd(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddFluentValidatorsFromAssemblies(typeof(PostSourceSpecValidator).Assembly);
        services.AddKeyedSingleton(ScfdModuleConstants.ServiceKey, (provider, _) =>
            ScfdEnumMappings.CreateDataSource(provider.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.ConnectionString));
        // Keyed by the set's own name, so the migration set opens its connections here, never on the host's database.
        services.AddKeyedSingleton<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey, (provider, _) =>
            new DataSourceConnectionFactory(provider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey)));
        services.AddDbContext<ScfdDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), ScfdEnumMappings.MapOnContext)
            .UseSnakeCaseNamingConvention()
            // Added to this context alone: the sdk's registration would attach it to every context of the host.
            .AddInterceptors(new AuditInterceptor(provider.GetRequiredService<TimeProvider>())));
        services.AddDatabaseBespokeMigrationSet(ScfdModuleConstants.MigrationSetName, typeof(ScfdModuleAssembly).Assembly, migrations =>
        {
            migrations.Provider = DatabaseProvider.Postgres;
            migrations.Version = MigrationVersionMapper.ToVersion(typeof(ScfdModuleAssembly).Assembly);
            migrations.RenamedFrom(ScfdModuleConstants.FormerMigrationSetName);
        });
        services.AddScoped<PostgresPostPublisherRepository>();
        services.AddScoped<PostgresPostSourceRepository>();
        services.AddScoped<IRegistrationBroker, ModuleRegistrationBroker>();
        services.AddScoped<IPostPublisherDeclarations, ModuleRegistrationBroker>();
        services.AddScoped<IPostSourceDeclarations, ModuleRegistrationBroker>();
        services.AddScoped<PostSourceSectionRegistration>();
        services.TryAddKeyedSingleton<ICaptureProcessor, SavedReadingProcessor>(ICaptureProcessor.DefaultKey);
        ListingFieldMaps.TryAddTo(services);
        services.AddHealthChecks().AddDatabaseReadinessCheck<ScfdDbContext>();

        services.AddValidatedOptions<ScfdModuleOptions>(null, rules => rules
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString), "ScfdModuleOptions.ConnectionString must be set.")
            .Validate(
                options => string.IsNullOrEmpty(options.OperatorApiKey) || IsScfdSecret(options.OperatorApiKey),
                $"ScfdModuleOptions.OperatorApiKey must be '{ApiKeyConstants.Marker}' followed by {ApiKeyConstants.RandomLength} letters and digits."));
        return services.AddOptions<ScfdModuleOptions>();
    }

    /// <summary>Answers core's API key scheme from the module's key table and the operator key — for a host that serves
    /// SCFD's HTTP API with <c>AddApiKeyAuthentication</c>, marker <see cref="ApiKeyConstants.Marker"/>.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdApiKeys(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IApiKeyRepository, ModuleApiKeyRepository>();
        return services;
    }

    private static bool IsScfdSecret(string candidate) =>
        candidate.Length == ApiKeyConstants.Marker.Length + ApiKeyConstants.RandomLength
        && candidate.StartsWith(ApiKeyConstants.Marker, StringComparison.Ordinal)
        && candidate.AsSpan(ApiKeyConstants.Marker.Length).IndexOfAnyExcept(ApiKeyOptions.Alphabet) < 0;
}
