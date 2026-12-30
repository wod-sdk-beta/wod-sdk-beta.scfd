using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Api.Configurations;

/// <summary>Checks the store for a host verb, as a deployed start does.</summary>
internal static class StoreLevelVerbExtensions
{
    /// <summary>Tells whether this image may run on the store; a verb asks once its input parses, before it reads.</summary>
    /// <remarks>A usage mistake thus answers without a store, and a wrong store is never half written.</remarks>
    /// <param name="services">The built host's services.</param>
    /// <param name="verb">The verb's name, which leads the stderr line.</param>
    /// <param name="error">Standard error.</param>
    /// <param name="ct">The token that cancels the check.</param>
    /// <returns>Whether the verb may run; false after one line said what is wrong and what to do.</returns>
    internal static async Task<bool> TryCheckStoreLevelAsync(
        this IServiceProvider services,
        string verb,
        TextWriter error,
        CancellationToken ct)
    {
        // A provider with no migration set, such as one of stubbed brokers, has no level to compare.
        if (services.GetService<IMigrationSetRegistry>() is null)
            return true;

        string problem;
        if ((await services.CheckMigrationLevelsAsync(null, ct)).IsFailure(out var failure, out var reports))
            problem = failure.Message;
        else if (reports.FirstOrDefault(report => !report.MayRun) is { } report)
            // A count, not the labels: an empty store lacks every one of them.
            problem = report.State == MigrationLevelState.Behind
                ? $"the store is behind this image ({report.Set}, pending migrations: {report.Pending.Count}); run `migrate apply` first."
                : $"the store does not fit this image ({report.Describe().TrimEnd('.')}); run `migrate check`.";
        else if (await services.ListScfdStoreFailuresAsync(ct) is { Count: > 0 } failures)
            problem = $"SCFD cannot use this database: {string.Join("; ", failures)}.";
        else
            return true;

        await error.WriteLineAsync($"{verb}: {problem}");

        return false;
    }
}
