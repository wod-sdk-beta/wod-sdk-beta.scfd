using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke.Parsers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Api.Sources.Upgrade;

/// <summary>Uses the host's SCFD set and limits each write to the scripts that phase is allowed to see.</summary>
internal sealed class UpgradeMigrations(IServiceProvider services, IDbConnectionFactory connections)
{
    internal const int LastPreparationLevel = 84;
    internal const string Old037 = "94868a8ecf2a667f7cb121c7137779be85b8543942b48ff1be826e7ce44a7f8c";
    internal const string Current037 = "adabf1104b29fcb33593acae7c304a45944379dcdf6b03acc1f9f646e3fd86fa";
    private const string Label037 = "037-drop-post-verdict";
    private const string Set = ScfdModuleConstants.MigrationSetName;

    private readonly MigrationOptions _options = services.GetRequiredKeyedService<MigrationOptions>(Set);
    private readonly IMigrationDialect _dialect = services.GetRequiredKeyedService<IMigrationDialect>(Set);
    private readonly IMigrationHistoryRepository _history =
        services.GetRequiredKeyedService<IMigrationHistoryRepository>(Set);
    private readonly RawMigration[] _scripts = Value(services.GetRequiredKeyedService<IMigrationBroker>(Set).Read())
        .OrderBy(migration => migration.Name, StringComparer.Ordinal).ToArray();

    internal async Task<MigrationStatus> ReadStatusAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        if (_options.SetName != Set || _options.SchemaName != "public" || _options.TableName != "scfd_migration_history"
            || _scripts.Length < 85 || _scripts[36].Name != Label037 || _scripts[83].Name != "084-run-change-notify"
            || _scripts[84].Name != "085-post-publisher-logo-required"
            || _scripts.Where((script, index) =>
                !script.Name.StartsWith($"{index + 1:D3}-", StringComparison.Ordinal)).Any()
            || services.GetRequiredService<IMigrationChecksumHasher>().Hash(_scripts[36].ApplySql) != Current037)
            throw new UpgradeRefusal("The SCFD migration set differs from the supported upgrade path.");

        // Status is read-only. Only the SDK's locked write verbs rename the former journal.
        var former = new MigrationHistoryRepository(_dialect,
            _options with { TableName = ScfdModuleConstants.FormerMigrationSetName + "_migration_history" });
        var currentExists = await _history.ExistsAsync(connection, null, ct);
        if (currentExists == await former.ExistsAsync(connection, null, ct))
            throw new UpgradeRefusal("Expected exactly one existing SCFD or Harvest migration journal.");

        var runner = currentExists
            ? services.GetRequiredKeyedService<IMigrationRunnerService>(Set)
            : Runner(_scripts, former);
        var status = Value(await runner.GetStatusAsync(ct));
        var level = status.Applied.Count;
        if (level < 37 || level + status.Pending.Count != _scripts.Length || status.Orphaned.Count != 0
            || status.Applied.Where((row, index) => row.Ordinal != index + 1 || row.Label != _scripts[index].Name
                || row.Checksum is not { Length: 64 }).Any()
            || status.Pending.Where((step, index) => step.Label != _scripts[level + index].Name).Any())
            throw new UpgradeRefusal("Expected a complete, matching migration journal from 001 through at least 037.");

        if (status.Drifted.Count != 0 && (status.Drifted is not [{ Ordinal: 37, Label: Label037, Checksum: Current037 }]
            || status.Applied[36].Checksum != Old037))
            throw new UpgradeRefusal("Unrecognized checksum drift. Only the known 037 comment change can be repaired.");

        return status;
    }

    internal async Task<MigrationStatus> VerifyAsync(NpgsqlConnection connection, int level, CancellationToken ct)
    {
        var status = await ReadStatusAsync(connection, ct);
        if (status.Applied.Count != level || status.Drifted.Count != 0)
            throw new UpgradeRefusal("The migration journal did not reach the expected clean level.");

        return status;
    }

    internal async Task RepairAsync(MigrationStatus status, CancellationToken ct)
    {
        // RepairChecksumsAsync repairs every drift it sees. Give it only 037 and guard its write in the transaction.
        var runner = Runner([_scripts[36]], new UpgradeHistory(_history, status.Applied));
        var report = Value(await runner.RepairChecksumsAsync(ct));
        if (!report.Changed || report.Labels is not [{ Label: Label037 }])
            throw new UpgradeRefusal("The SDK did not report the expected 037 repair.");
    }

    internal async Task ApplyAsync(MigrationStatus status, CancellationToken ct)
    {
        var runner = Runner(_scripts[..LastPreparationLevel], new UpgradeHistory(_history, status.Applied));
        Value(await runner.ApplyAsync("sources prepare-upgrade", ct));
    }

    private MigrationRunnerService Runner(RawMigration[] scripts, IMigrationHistoryRepository history) => new(
        new BoundedBroker(scripts), history, connections, _options,
        services.GetRequiredService<ILogger<MigrationRunnerService>>(),
        services.GetRequiredService<IMigrationChecksumHasher>(),
        services.GetRequiredService<ISqlStatementParser>(),
        services.GetRequiredService<TimeProvider>(), _dialect, services.GetService<IOptions<MigrationAuditOptions>>());

    private static T Value<T>(Result<T> result) where T : notnull
    {
        if (result is Result<T>.Success success)
            return success.Value;

        var error = ((Result<T>.Failure)result).Error;
        var script = error.Metadata?.GetValueOrDefault(MigrationConstants.ScriptFailedMetadataKey) as string;
        var step = script is null ? "" : $" at {script}";
        throw new UpgradeRefusal($"The SDK returned {error.Type}{step}. Check migration status before resuming.");
    }

    private sealed class BoundedBroker(RawMigration[] scripts) : IMigrationBroker
    {
        /// <inheritdoc />
        public Result<IReadOnlyList<RawMigration>> Read() => Result<IReadOnlyList<RawMigration>>.Ok(scripts);
    }
}
