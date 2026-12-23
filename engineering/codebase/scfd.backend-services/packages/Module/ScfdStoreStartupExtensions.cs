using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Store;

namespace WoD.Sdk.Beta.Be.Scfd.Module;

/// <summary>Brings the module's store up at boot: creates the database, checks it, migrates it, checks again.</summary>
public static class ScfdStoreStartupExtensions
{
    /// <summary>Creates, checks and migrates the store, stamped <paramref name="appliedBy"/>.</summary>
    /// <param name="services">The root service provider of a host that called <c>AddScfd</c>.</param>
    /// <param name="appliedBy">The stamp on applied history rows, such as <c>startup</c> or <c>deploy</c>.</param>
    /// <param name="cancellationToken">The token that cancels the boot.</param>
    /// <returns>The labels of the migrations applied, empty when the store was current.</returns>
    /// <exception cref="InvalidOperationException">The store cannot be booted; the message names why.</exception>
    public static async Task<IReadOnlyList<string>> MigrateScfdOnStartupAsync(
        this IServiceProvider services, string appliedBy = "startup", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        RequireFiles(services);

        var connectionString = services.GetRequiredService<IOptions<ScfdModuleOptions>>().Value.ConnectionString;
        var dialect = services.GetRequiredKeyedService<IMigrationDialect>(ScfdModuleConstants.MigrationSetName);
        await dialect.EnsureDatabaseExistsAsync(connectionString, cancellationToken);

        var connections = services.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey);
        StoreProbe probe;
        await using (var connection = await connections.CreateOpenAsync(cancellationToken))
            probe = await StoreSelfTest.ProbeBeforeMigrationAsync(connection, cancellationToken);
        ThrowIfRefused(probe);

        var runner = services.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        var applied = (await runner.ApplyPendingAsync(appliedBy, cancellationToken)).ValueOrThrow();
        // The migrator shares the data source, which read the database's types before the set made its enums.
        await services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).ReloadTypesAsync(cancellationToken);

        await using (var connection = await connections.CreateOpenAsync(cancellationToken))
            probe = await StoreSelfTest.ProbeAfterMigrationAsync(connection, probe, cancellationToken);
        ThrowIfRefused(probe);
        await services.GetRequiredService<CapturePartitions>().EnsureAsync(cancellationToken);

        return applied;
    }

    /// <summary>Checks the store without changing it.</summary>
    /// <param name="services">The root service provider of a host that called <c>AddScfd</c>.</param>
    /// <param name="cancellationToken">The token that cancels the checks.</param>
    /// <returns>The store verification operation.</returns>
    /// <exception cref="InvalidOperationException">The store fails its checks; the message names why.</exception>
    public static async Task VerifyScfdStoreAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        RequireFiles(services);

        var connections = services.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey);
        await using var connection = await connections.CreateOpenAsync(cancellationToken);
        var probe = await StoreSelfTest.ProbeBeforeMigrationAsync(connection, cancellationToken);
        ThrowIfRefused(probe);
        ThrowIfRefused(await StoreSelfTest.ProbeAfterMigrationAsync(connection, probe, cancellationToken));
    }

    /// <summary>Refuses a boot with no Files upload broker bound.</summary>
    private static void RequireFiles(IServiceProvider services)
    {
        if (!services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IFileUploadsBroker)))
            throw new InvalidOperationException(
                "SCFD uploads each publisher's logo to Files when it declares the publisher, but this host binds no IFileUploadsBroker. "
                + "A service host binds the Files client from Scfd:Assets:Files (BaseAddress, and ApiKey or Identity); "
                + "a test host calls services.AddFakeFiles() from WoD.Sdk.Beta.Be.Files.Testing.");
    }

    private static void ThrowIfRefused(StoreProbe probe)
    {
        var failures = StoreSelfTest.Evaluate(probe);

        if (failures.Count > 0)
            throw new InvalidOperationException(StoreSelfTest.Describe(failures));
    }
}
