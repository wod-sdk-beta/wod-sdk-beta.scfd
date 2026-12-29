using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Audit;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Data.Postgres.Connections;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Observability.HealthChecks;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Store;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;

namespace WoD.Sdk.Beta.Be.Scfd.Module;

/// <summary>Registers the in-process SCFD module (Form 1).</summary>
public static class ScfdModuleServiceCollectionExtensions
{
    /// <summary>Registers the module's store, migration set and readiness check.</summary>
    /// <remarks>Migrate the store before the first read.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The options builder through which the host sets the connection string, read on first use.</returns>
    public static OptionsBuilder<ScfdModuleOptions> AddScfd(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddUtcClock();
        services.AddErrorTexts(typeof(ScfdErrorText).Assembly, typeof(ScfdModuleAssembly).Assembly, typeof(PageTexts).Assembly);
        services.AddKeyedSingleton(ScfdModuleConstants.ServiceKey, (provider, _) =>
            ScfdEnumMappings.CreateDataSource(provider.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.ConnectionString));
        // Keyed by the set's own name, so the migration set opens its connections here, never on the host's database.
        services.AddKeyedSingleton<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey, (provider, _) =>
            new StoreUpkeepConnectionFactory(provider.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.ConnectionString));
        services.AddSingleton<CapturePartitions>();
        services.TryAddSingleton<IContentSourceImagePolicyRepository, PostgresContentSourceImagePolicyRepository>();
        services.AddDbContext<ScfdDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), ScfdEnumMappings.MapOnContext)
            .UseSnakeCaseNamingConvention()
            // EF caches a model per context type; a host that composes sources gets a model of its own sources.
            .ReplaceService<IModelCacheKeyFactory, ScfdModelCacheKeyFactory>()
            // Added to this context alone: the sdk's registration would attach it to every context of the host.
            .AddInterceptors(new AuditInterceptor(provider.GetRequiredService<TimeProvider>())),
            // Built once per host: they hold singletons alone, and a build per scope cost more than the context.
            optionsLifetime: ServiceLifetime.Singleton);
        services.AddDatabaseBespokeMigrationSet(ScfdModuleConstants.MigrationSetName, typeof(ScfdModuleAssembly).Assembly, migrations =>
        {
            migrations.Provider = DatabaseProvider.Postgres;
            migrations.Version = MigrationVersionMapper.ToVersion(typeof(ScfdModuleAssembly).Assembly);
        });
        services.RefuseEarlierStores();
        services.AddSingletonValidatorsFromAssemblies(typeof(ScfdModuleAssembly).Assembly,
            typeof(IContentPublisherRepository).Assembly, typeof(ScfdValidationAssembly).Assembly);
        // The validators take these two, so both live as long as the host.
        services.TryAddSingleton<IPipelineCapabilities, ModulePipelineCapabilities>();
        services.TryAddSingleton<IDeliveryCapabilities, ModuleDeliveryCapabilities>();
        services.TryAddScoped<IContentPublisherRepository, PostgresContentPublisherRepository>();
        services.TryAddScoped<IContentPublisherTextRepository, PostgresContentPublisherTextRepository>();
        services.TryAddScoped<IContentSourceRepository, PostgresContentSourceRepository>();
        services.TryAddScoped<IContentSourceCategoryRepository, PostgresContentSourceCategoryRepository>();
        services.AddScoped<IContentSourceSettingsRepository, PostgresContentSourceSettingsRepository>();
        services.TryAddSingleton<EligibleContentSources>();
        services.TryAddSingleton<SourceReaders>();
        services.TryAddScoped<IContentPublisherSyncService, ContentPublisherSyncService>();
        services.TryAddScoped<IContentSourceSyncService, ContentSourceSyncService>();
        services.TryAddScoped<IContentSourceCategorySyncService, ContentSourceCategorySyncService>();
        services.TryAddScoped<IContentSourceModeService, ContentSourceModeService>();
        services.TryAddScoped<IPipelineScheduleService, PipelineScheduleService>();
        services.TryAddScoped<PipelinePlanSyncService>();
        services.TryAddScoped<IContentPackageSyncService, ContentPackageSyncService>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContentPackageSyncHook, ScfdContentPackageSyncHook>());
        services.AddOptions<ScfdContentSourceOptions>();
        services.AddScoped<IRegistrationBroker, ModuleRegistrationBroker>();
        services.TryAddKeyedSingleton<ICaptureProcessor, SavedReadingProcessor>(ICaptureProcessor.DefaultKey);
        ListingFieldMaps.TryAddTo(services);
        ApplicationDeadlineMappers.TryAddTo(services);
        services.AddHealthChecks().AddDatabaseReadinessCheck<ScfdDbContext>();

        services.AddValidatedOptions<ScfdModuleOptions>(null, rules => rules
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString), "ScfdModuleOptions.ConnectionString must be set.")
            .Validate(
                options => string.IsNullOrEmpty(options.OperatorApiKey) || IsScfdSecret(options.OperatorApiKey),
                $"ScfdModuleOptions.OperatorApiKey must be '{ApiKeyConstants.Marker}' followed by {ApiKeyConstants.RandomLength} letters and digits.")
            // The Files client ends a call itself at 100 seconds, so a longer value would promise what it does not keep.
            .Validate(options => options.SyncFilesTimeout > TimeSpan.Zero && options.SyncFilesTimeout <= TimeSpan.FromSeconds(100),
                "ScfdModuleOptions.SyncFilesTimeout (Scfd:Assets:Files:SyncTimeout) must be positive and at most 100 seconds."));
        return services.AddOptions<ScfdModuleOptions>();
    }

    /// <summary>Answers core's API key scheme (<see cref="ApiKeyConstants.Marker"/>) with the module's keys.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdApiKeys(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddScoped<IApiKeyRepository, ModuleApiKeyRepository>();
        return services;
    }

    private static bool IsScfdSecret(string candidate) =>
        candidate.Length == ApiKeyConstants.Marker.Length + ApiKeyConstants.RandomLength
        && candidate.StartsWith(ApiKeyConstants.Marker, StringComparison.Ordinal)
        && candidate.AsSpan(ApiKeyConstants.Marker.Length).IndexOfAnyExcept(ApiKeyOptions.Alphabet) < 0;
}
