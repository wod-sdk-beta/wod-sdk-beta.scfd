using System.Data.Common;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;

namespace Scfd.Api.Sources.Upgrade;

/// <summary>Rechecks the journal under the SDK lock and permits only the known 037 repair.</summary>
internal sealed class UpgradeHistory(IMigrationHistoryRepository inner, IReadOnlyList<MigrationHistoryEntry> expected)
    : IMigrationHistoryRepository
{
    /// <inheritdoc />
    public Task<bool> ExistsAsync(
        DbConnection connection, DbTransaction? transaction, CancellationToken ct = default) =>
        inner.ExistsAsync(connection, transaction, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MigrationHistoryEntry>> GetAppliedAsync(
        DbConnection connection, DbTransaction? transaction, CancellationToken ct = default)
    {
        var rows = await inner.GetAppliedAsync(connection, transaction, ct);
        if (rows.Count != expected.Count || rows.Where((row, index) =>
            row.Ordinal != expected[index].Ordinal || row.Name != expected[index].Name
            || row.Checksum != expected[index].Checksum).Any())
            throw new UpgradeRefusal("The migration journal changed since preflight. Check status before resuming.");

        return rows;
    }

    /// <inheritdoc />
    public async Task UpdateChecksumAsync(DbConnection connection, DbTransaction? transaction, int ordinal,
        string checksum, CancellationToken ct = default)
    {
        if (transaction is null || ordinal != 37 || checksum != UpgradeMigrations.Current037
            || expected[36].Ordinal != 37 || expected[36].Name != "drop-post-verdict"
            || expected[36].Checksum != UpgradeMigrations.Old037)
            throw new UpgradeRefusal("Refusing an unexpected checksum change.");

        // The SDK finds drift before opening the repair transaction. Recheck all rows inside it, excluding
        // concurrent inserts as well as edits. The SDK writes the checksum and its audit event together.
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "LOCK TABLE public.scfd_migration_history IN SHARE ROW EXCLUSIVE MODE NOWAIT";
        await command.ExecuteNonQueryAsync(ct);
        await GetAppliedAsync(connection, transaction, ct);
        await inner.UpdateChecksumAsync(connection, transaction, ordinal, checksum, ct);
    }

    /// <inheritdoc />
    public async Task EnsureTableAsync(
        DbConnection connection, DbTransaction? transaction, CancellationToken ct = default)
    {
        await GetAppliedAsync(connection, transaction, ct);
        await inner.EnsureTableAsync(connection, transaction, ct);
    }

    /// <inheritdoc />
    public Task RecordAsync(DbConnection connection, DbTransaction? transaction, MigrationHistoryEntry entry,
        CancellationToken ct = default) => inner.RecordAsync(connection, transaction, entry, ct);

    /// <inheritdoc />
    public Task UpdateKindAsync(DbConnection connection, DbTransaction? transaction, int ordinal, string kind,
        string? contractSince, CancellationToken ct = default) =>
        inner.UpdateKindAsync(connection, transaction, ordinal, kind, contractSince, ct);

    /// <inheritdoc />
    public Task RemoveAsync(DbConnection connection, DbTransaction? transaction, int ordinal,
        CancellationToken ct = default) =>
        throw new NotSupportedException("Upgrade preparation never removes journal entries.");
}
