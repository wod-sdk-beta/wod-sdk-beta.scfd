using System.Data;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Api.Sources.Upgrade;

/// <summary>Prepares a quiesced legacy store for the regular migration command. Never runs on startup.</summary>
internal static class PrepareUpgradeVerb
{
    // A session lock spans both SDK transactions and the Files calls. The SDK takes its own set lock per verb.
    private const string Acquire = "SELECT pg_try_advisory_lock(hashtext('scfd.sources'), hashtext('prepare-upgrade'))";
    private const string Release = "SELECT pg_advisory_unlock(hashtext('scfd.sources'), hashtext('prepare-upgrade'))";

    internal static async Task<int> RunAsync(IServiceProvider services, string database, bool repair037,
        TextWriter output, TextWriter error, CancellationToken ct)
    {
        var stage = "database confirmation";
        try
        {
            await using var scope = services.CreateAsyncScope();
            var scoped = scope.ServiceProvider;
            var factory = scoped.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey);
            await using var connection = (NpgsqlConnection)await factory.CreateOpenAsync(ct);
            if (await ScalarAsync(connection, "SELECT current_database()", ct) is not string actual
                || actual != database)
                throw new UpgradeRefusal("--confirm must match the connected database name.");

            stage = "upgrade lock";
            if (await ScalarAsync(connection, Acquire, ct) is not true)
                throw new UpgradeRefusal("Another upgrade preparation holds the lock.");

            try
            {
                stage = "journal preflight";
                var migrations = new UpgradeMigrations(scoped, factory);
                var status = await migrations.ReadStatusAsync(connection, ct);
                if (status.Drifted.Count != 0 && !repair037)
                    throw new UpgradeRefusal("The known comment change needs explicit --repair-037.");

                var level = status.Applied.Count;
                if (level <= UpgradeMigrations.LastPreparationLevel)
                {
                    stage = "Files preflight";
                    if (scoped.GetService<IFileUploadsBroker>() is null
                        || scoped.GetService<IFileStoreBroker>() is null)
                        throw new UpgradeRefusal("Configure the Files upload and store brokers before preparation.");
                }

                if (status.Drifted.Count != 0)
                {
                    stage = "037 checksum repair";
                    await migrations.RepairAsync(status, ct);
                    status = await migrations.VerifyAsync(connection, level, ct);
                    await output.WriteLineAsync("Repaired the 037 checksum and verified the journal.");
                }

                if (level > UpgradeMigrations.LastPreparationLevel)
                {
                    await output.WriteLineAsync("Migration 085 is already recorded. No logo preparation is needed.");
                    return 0;
                }

                if (level < UpgradeMigrations.LastPreparationLevel)
                {
                    stage = "migrations through 084";
                    await migrations.ApplyAsync(status, ct);
                    await migrations.VerifyAsync(connection, UpgradeMigrations.LastPreparationLevel, ct);
                }

                await output.WriteLineAsync("Verified migrations through 084.");
                stage = "publisher logo backfill";
                var code = await PublisherLogoBackfill.RunAsync(scoped, connection, output, error, ct);
                if (code != 0)
                    await error.WriteLineAsync("Publisher logo backfill failed. Resume with sources prepare-upgrade.");
                else
                    await output.WriteLineAsync("Preparation complete. Run the standard migrate apply command next.");

                return code;
            }
            finally
            {
                if (connection.State == ConnectionState.Open)
                    await ScalarAsync(connection, Release, CancellationToken.None);
            }
        }
        catch (UpgradeRefusal refusal)
        {
            await error.WriteLineAsync($"sources prepare-upgrade failed during {stage}. {refusal.Message}");
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            await error.WriteLineAsync($"sources prepare-upgrade failed during {stage} ({exception.GetType().Name}).");
        }

        return 1;
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(ct);
    }
}
