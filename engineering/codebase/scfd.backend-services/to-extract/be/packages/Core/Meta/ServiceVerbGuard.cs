using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Meta;

/// <summary>Runs a host verb so that a store error, a timeout and a cancellation each end in one stderr line.</summary>
public static class ServiceVerbGuard
{
    /// <summary>Holds the exit code of a store error or a timeout: the code of a verb's refusal.</summary>
    public const int StoreErrorExitCode = 1;

    /// <summary>Holds the exit code of a cancelled verb, as a shell reports an interrupt.</summary>
    public const int CancelledExitCode = 130;

    /// <summary>Adds a verb that runs on the built host's services behind <see cref="GuardAsync"/>.</summary>
    /// <param name="verbs">The host's verbs.</param>
    /// <param name="name">The first argument that selects the verb, such as <c>reindex</c>.</param>
    /// <param name="run">Runs the verb over the host's root provider, its arguments and the streams.</param>
    /// <returns>The verbs, for chaining.</returns>
    public static ServiceVerbs AddGuardedHostVerb(
        this ServiceVerbs verbs,
        string name,
        Func<IServiceProvider, ServiceVerbInvocation, CancellationToken, Task<int>> run)
    {
        ArgumentNullException.ThrowIfNull(verbs);
        ArgumentNullException.ThrowIfNull(run);

        return verbs.AddHostVerb(name, (services, verb, ct) => GuardAsync(name, token => run(services, verb, token), verb.Error, ct));
    }

    /// <summary>Runs one verb; a store error or timeout exits 1 and a cancellation 130, with one stderr line.</summary>
    /// <remarks>Any other exception escapes, so a bug stays loud.</remarks>
    /// <param name="name">The verb's name, which leads the stderr line.</param>
    /// <param name="run">Runs the verb.</param>
    /// <param name="error">Standard error.</param>
    /// <param name="ct">The token that cancels the verb; <see cref="CancellationToken.None"/> when deployed.</param>
    /// <returns>The verb's exit code: 1 after a store error or a timeout, 130 after a cancellation.</returns>
    public static async Task<int> GuardAsync(
        string name,
        Func<CancellationToken, Task<int>> run,
        TextWriter error,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(error);

        try
        {
            return await run(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await error.WriteLineAsync($"{name}: cancelled.");

            return CancelledExitCode;
        }
        catch (OperationCanceledException)
        {
            // Nobody cancelled the verb, so a client gave up waiting on its own timeout.
            await error.WriteLineAsync($"{name}: a request timed out.");

            return StoreErrorExitCode;
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException or TimeoutException)
        {
            // An update error wraps the database's own; that one names what failed.
            var cause = exception is DbUpdateException { InnerException: { } inner } ? inner : exception;
            // The message stays out: it can quote a connection string or a row.
            await error.WriteLineAsync($"{name}: the store failed ({ExceptionNames.NameOf(cause)}); "
                + "check the database connection and run `migrate check`.");

            return StoreErrorExitCode;
        }
    }
}
