using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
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
        this IServiceProvider services,
        string appliedBy = "startup",
        CancellationToken cancellationToken = default)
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
        ThrowIfRefused(StoreSelfTest.Evaluate(probe));

        var runner = services.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        var applied = (await runner.ApplyPendingAsync(appliedBy, cancellationToken)).ValueOrThrow();
        // A data source that was used before the set made its enums does not know them.
        await services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).ReloadTypesAsync(cancellationToken);

        await using (var connection = await connections.CreateOpenAsync(cancellationToken))
            probe = await StoreSelfTest.ProbeAfterMigrationAsync(connection, probe, cancellationToken);
        ThrowIfRefused(StoreSelfTest.Evaluate(probe));
        await EnsureCapturePartitionsAsync(services, cancellationToken);
        await services.GetRequiredService<IContentSourceImagePolicyRepository>().EnsureCutoffAsync(cancellationToken);

        return applied;
    }

    /// <summary>Readies the capture partitions; a failure is left to the daily upkeep unless this month has none.</summary>
    private static async Task EnsureCapturePartitionsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        try
        {
            await services.GetRequiredService<CapturePartitions>().EnsureAsync(cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            if (await IsThisMonthAtRiskAsync(services, cancellationToken))
                throw;

            services.GetRequiredService<ILogger<CapturePartitions>>().PartitionCreationFailed(ExceptionNames.NameOf(error));
            return;
        }

        // The upkeep ends without an error too when captures stayed in use.
        if (await IsThisMonthAtRiskAsync(services, cancellationToken))
            throw new InvalidOperationException("SCFD refuses to start: scfd.captures has no partition for this month, and once captures are "
                + "stored without one it can never get its own. Something kept the table in use; end it and start again.");
    }

    /// <summary>Tells whether captures stored now would cost this month the partition it does not have yet.</summary>
    /// <remarks>A month <c>captures_default</c> already holds is past saving, so it holds no boot back.</remarks>
    private static async Task<bool> IsThisMonthAtRiskAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var store = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        // Another host may be creating the partition at this moment; its work shows once its lock is free.
        await using (var others = store.CreateCommand(AdvisoryLocks.LockCapturePartitions))
            await others.ExecuteNonQueryAsync(cancellationToken);

        return await PostgresLinkRepository.IsCapturePartitionMissingAsync(store, services.GetRequiredService<IUtcClock>().UtcNow,
            cancellationToken);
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
        ThrowIfRefused(await services.ListScfdStoreFailuresAsync(cancellationToken));
    }

    /// <summary>Lists what a migrated store fails of the checks, without changing it; empty when none.</summary>
    internal static async Task<IReadOnlyList<string>> ListScfdStoreFailuresAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        var connections = services.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey);
        await using var connection = await connections.CreateOpenAsync(cancellationToken);
        var probe = await StoreSelfTest.ProbeBeforeMigrationAsync(connection, cancellationToken);
        var failures = StoreSelfTest.Evaluate(probe);

        // The second probe calls pg_trgm, which a store the first one refuses may not reach.
        return failures.Count > 0 ? failures : StoreSelfTest.Evaluate(await StoreSelfTest.ProbeAfterMigrationAsync(connection, probe, cancellationToken));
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

    private static void ThrowIfRefused(IReadOnlyList<string> failures)
    {
        if (failures.Count > 0)
            throw new InvalidOperationException(StoreSelfTest.Describe(failures));
    }
}
