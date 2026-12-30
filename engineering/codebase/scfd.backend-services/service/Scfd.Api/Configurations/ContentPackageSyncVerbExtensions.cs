using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;

namespace Scfd.Api.Configurations;

/// <summary>Runs the startup content package sync for a host verb that starts collection or provisions sources.</summary>
internal static class ContentPackageSyncVerbExtensions
{
    /// <summary>Runs the sync a serving startup runs, and tells the verb's caller in one line when it fails.</summary>
    /// <remarks>The line carries the error's type, never its text; the sync logs its own terminal event.</remarks>
    /// <param name="services">The built host's services.</param>
    /// <param name="command">The verb and command that lead the line, such as <c>pipelines run</c>.</param>
    /// <param name="stopped">What the failure prevented, such as <c>no run was started</c>.</param>
    /// <param name="error">Standard error.</param>
    /// <param name="ct">The token that cancels the sync.</param>
    /// <returns>Whether the sync committed; false after the line was written.</returns>
    internal static async Task<bool> TrySyncContentPackagesAsync(
        this IServiceProvider services,
        string command,
        string stopped,
        TextWriter error,
        CancellationToken ct)
    {
        if (await services.SyncScfdContentPackagesAsync(ct) is not Result<ContentPackageSyncSummary>.Failure failure)
            return true;

        await error.WriteLineAsync($"{command}: the content package sync failed ({failure.Error.Type}); {stopped}.");

        return false;
    }
}
