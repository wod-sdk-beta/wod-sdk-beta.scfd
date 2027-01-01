using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Store;

/// <summary>Runs the store's migration set, and refuses a database that holds an earlier release's store.</summary>
/// <remarks>The SDK alone would only name changed files, or build this schema over tables that have no journal.</remarks>
internal sealed class StoreMigrationRunnerService(IMigrationRunnerService inner, IDbConnectionFactory connections) : IMigrationRunnerService
{
    /// <summary>Tells what the database holds and what this version needs, on one line.</summary>
    internal const string Refusal = "this version starts a new schema and needs an empty database; this one holds the store of an earlier release, "
        + "and nothing in it was changed (engineering/deployment/deployment.md § Start a new store)";

    /// <summary>Holds the name every earlier release gave its first migration; this set starts with another.</summary>
    private const string EarlierFirstMigration = "baseline";

    /// <summary>Finds a table of the store, by its name now or by the first releases' <c>public.harvest_*</c>.</summary>
    private const string AnyTable = """
        SELECT EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p') AND (n.nspname = 'scfd' OR n.nspname = 'public' AND c.relname LIKE 'harvest\_%'))
        """;

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<string>>> ApplyPendingAsync(string appliedBy, CancellationToken ct = default)
    {
        return GuardAsync(() => inner.ApplyPendingAsync(appliedBy, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> ApplyAsync(string appliedBy, CancellationToken ct = default)
    {
        return GuardAsync(() => inner.ApplyAsync(appliedBy, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationDryRunReport>> DryRunPendingAsync(CancellationToken ct = default)
    {
        return GuardAsync(() => inner.DryRunPendingAsync(ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationPlan>> PlanAsync(CancellationToken ct = default)
    {
        return GuardAsync(() => inner.PlanAsync(ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationStatus>> GetStatusAsync(CancellationToken ct = default)
    {
        return GuardAsync(() => inner.GetStatusAsync(ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationLevelReport>> CheckLevelAsync(CancellationToken ct = default)
    {
        return GuardAsync(() => inner.CheckLevelAsync(ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<string>>> RollbackAsync(int? targetOrdinal = null, CancellationToken ct = default)
    {
        return GuardAsync(() => inner.RollbackAsync(targetOrdinal, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> RollbackToAsync(int targetOrdinal, CancellationToken ct = default)
    {
        return GuardAsync(() => inner.RollbackToAsync(targetOrdinal, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> ForgetAboveAsync(
        int aboveOrdinal,
        bool force = false,
        CancellationToken ct = default)
    {
        return GuardAsync(() => inner.ForgetAboveAsync(aboveOrdinal, force, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> RepairChecksumsAsync(CancellationToken ct = default)
    {
        return GuardAsync(() => inner.RepairChecksumsAsync(ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> BaselineToAsync(int? throughOrdinal = null, CancellationToken ct = default)
    {
        return GuardAsync(() => inner.BaselineToAsync(throughOrdinal, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> ClaimSchemaAsync(
        string owner,
        string instance,
        CancellationToken ct = default)
    {
        return GuardAsync(() => inner.ClaimSchemaAsync(owner, instance, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> SeedAsync(string appliedBy, CancellationToken ct = default)
    {
        return GuardAsync(() => inner.SeedAsync(appliedBy, ct), ct);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<MigrationLockHolder>>> GetLockHoldersAsync(CancellationToken ct = default)
    {
        return inner.GetLockHoldersAsync(ct);
    }

    /// <inheritdoc />
    public Task<Result<MigrationOperationReport>> UnlockAsync(CancellationToken ct = default)
    {
        return inner.UnlockAsync(ct);
    }

    /// <inheritdoc />
    public Task<int?> ReadSetLevelAsync(string setName, CancellationToken ct = default)
    {
        return inner.ReadSetLevelAsync(setName, ct);
    }

    /// <inheritdoc />
    public string? ReadDatabaseName()
    {
        return inner.ReadDatabaseName();
    }

    private async Task<Result<T>> GuardAsync<T>(Func<Task<Result<T>>> run, CancellationToken ct) where T : notnull
    {
        return await HoldsEarlierStoreAsync(ct) ? Result<T>.Fail(AppErrorFactory.Conflict(Refusal)) : await run();
    }

    private async Task<bool> HoldsEarlierStoreAsync(CancellationToken ct)
    {
        // Read before the journal: a host that builds the store meanwhile commits its tables and their rows together.
        bool holdsTables = await HoldsTablesAsync(ct);

        return await inner.GetStatusAsync(ct) switch
        {
            Result<MigrationStatus>.Success { Value.Applied: [] } => holdsTables,
            Result<MigrationStatus>.Success { Value.Applied: [{ Ordinal: 1, Name: EarlierFirstMigration }, ..] } => true,
            _ => false,
        };
    }

    /// <summary>Tells whether the store's tables stand; a set rolled back to nothing leaves none.</summary>
    private async Task<bool> HoldsTablesAsync(CancellationToken ct)
    {
        await using var connection = await connections.CreateOpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = AnyTable;

        return await command.ExecuteScalarAsync(ct) is true;
    }
}

/// <summary>Puts <see cref="StoreMigrationRunnerService"/> before the SDK's runner of the store's set.</summary>
internal static class StoreMigrationRunnerServiceCollectionExtensions
{
    /// <summary>Makes every migrate verb and host start of the set refuse an earlier release's store.</summary>
    internal static void RefuseEarlierStores(this IServiceCollection services)
    {
        var sdk = services.Single(service => service.ServiceType == typeof(IMigrationRunnerService)
            && ScfdModuleConstants.MigrationSetName.Equals(service.ServiceKey));
        services.Remove(sdk);
        services.AddKeyedSingleton<IMigrationRunnerService>(ScfdModuleConstants.MigrationSetName, (provider, key) =>
            new StoreMigrationRunnerService((IMigrationRunnerService)sdk.KeyedImplementationFactory!(provider, key),
                // The database the SDK's runner opens: a migrate verb may have a connection string of its own.
                provider.GetService<MigrationConnectionOverride>() is { IsActive: true } migrate
                    ? migrate.GetFactory(DatabaseProvider.Postgres)
                    : provider.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey)));
    }
}
