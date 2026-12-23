using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Meta;

namespace Scfd.Api;

/// <summary>Holds the host's own verbs and runs each behind <see cref="GuardAsync"/>.</summary>
/// <remarks>Register every verb through <see cref="Add"/>; an unknown first word exits 2 with no host built.</remarks>
/// <example><c>new VerbGuard().Add(PipelinesVerb.Name, run).RunAsync(args, configure, configureApp)</c></example>
public sealed class VerbGuard
{
    /// <summary>Holds the verb that lists every verb.</summary>
    public const string HelpVerb = "help";

    /// <summary>Holds the exit code of an unknown verb: the usage code every verb answers.</summary>
    public const int UsageExitCode = 2;

    /// <summary>Holds the exit code of a store error: the code of a verb's refusal.</summary>
    public const int StoreErrorExitCode = 1;

    /// <summary>Holds the exit code of a cancelled verb, as a shell reports an interrupt.</summary>
    public const int CancelledExitCode = 130;

    private readonly List<(string Name, Func<IServiceProvider, ServiceVerbInvocation, CancellationToken, Task<int>> Run)> _verbs = [];

    /// <summary>Gets every verb the host answers, in the order <c>help</c> lists them.</summary>
    public IReadOnlyList<string> Names => [.. _verbs.Select(verb => verb.Name), .. ServiceVerbs.BuiltIn, HelpVerb];

    /// <summary>Adds a verb that runs on the built host's services without serving.</summary>
    /// <param name="name">The first argument that selects the verb, such as <c>pipelines</c>.</param>
    /// <param name="run">Runs the verb over the host's root provider, its arguments and the streams.</param>
    /// <returns>The verbs, for chaining.</returns>
    public VerbGuard Add(string name, Func<IServiceProvider, ServiceVerbInvocation, CancellationToken, Task<int>> run)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(run);

        _verbs.Add((name, run));
        return this;
    }

    /// <summary>Answers an unknown verb or <c>help</c>, else runs the host on the process console.</summary>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureBuilder">Configures the application builder (services).</param>
    /// <param name="configureApp">Configures middleware and endpoints; only a serving boot calls it.</param>
    /// <returns>The exit code: 2 for an unknown verb, else <see cref="ServiceHost"/>'s.</returns>
    public Task<int> RunAsync(string[] args, Action<WebApplicationBuilder> configureBuilder, Func<WebApplication, Task> configureApp) =>
        Answer(args, Console.Out, Console.Error) is { } exit
            ? Task.FromResult(exit)
            : ServiceHost.RunAsync(args, configureBuilder, configureApp, Register);

    /// <summary>Answers an unknown verb or <c>help</c>, else runs the host on the given streams.</summary>
    /// <remarks>For tests: <paramref name="ct"/> cancels a verb or stops a serving host.</remarks>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureBuilder">Configures the application builder (services).</param>
    /// <param name="configureApp">Configures middleware and endpoints; only a serving boot calls it.</param>
    /// <param name="output">Standard output for a verb.</param>
    /// <param name="error">Standard error for a verb.</param>
    /// <param name="ct">Token to cancel a verb or to stop a serving host.</param>
    /// <returns>The exit code: 2 for an unknown verb, else <see cref="ServiceHost"/>'s.</returns>
    public Task<int> RunAsync(string[] args, Action<WebApplicationBuilder> configureBuilder, Func<WebApplication, Task> configureApp,
        TextWriter output, TextWriter error, CancellationToken ct) =>
        Answer(args, output, error) is { } exit
            ? Task.FromResult(exit)
            : ServiceHost.RunAsync(args, configureBuilder, configureApp, Register, output, error, ct);

    /// <summary>Runs one verb; a store error or timeout exits 1 and a cancellation 130, with one stderr line.</summary>
    /// <remarks>Only the test overload passes a cancellable token; a deployed verb never exits 130.</remarks>
    /// <param name="name">The verb's name, which leads the stderr line.</param>
    /// <param name="run">Runs the verb.</param>
    /// <param name="error">Standard error.</param>
    /// <param name="ct">The token that cancels the verb; <see cref="CancellationToken.None"/> when deployed.</param>
    /// <returns>The verb's exit code: 1 after a store error or a timeout, 130 after a cancellation.</returns>
    public static async Task<int> GuardAsync(string name, Func<CancellationToken, Task<int>> run, TextWriter error, CancellationToken ct)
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
            string message = string.Join(' ', cause.Message.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            await error.WriteLineAsync($"{name}: the store failed ({cause.GetType().Name}: {message}); "
                + "check the database connection and run `migrate check`.");

            return StoreErrorExitCode;
        }
    }

    private void Register(ServiceVerbs verbs)
    {
        verbs.AddPreHostVerb(HelpVerb, verb =>
        {
            verb.Output.WriteLine(Help());
            return 0;
        });
        foreach (var (name, run) in _verbs)
            verbs.AddHostVerb(name, (services, verb, ct) => GuardAsync(name, token => run(services, verb, token), verb.Error, ct));
    }

    /// <summary>Answers <c>--help</c> and an unknown first word; null hands the arguments on.</summary>
    private int? Answer(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args is not [var first, ..])
            return null;
        if (first is "--help" or "-h")
        {
            output.WriteLine(Help());
            return 0;
        }
        if (first.StartsWith('-') || first.StartsWith('/') || first.Contains('=') || Names.Contains(first, StringComparer.Ordinal))
            return null;

        // Stands in for core: drop it once ServiceHost refuses a bare unknown word itself.
        error.WriteLine($"Unknown verb '{first}'; nothing was started.");
        error.WriteLine(Help());
        return UsageExitCode;
    }

    private string Help() =>
        "Usage: dotnet Scfd.Api.dll [<verb> [arguments]]\n"
        + "Verbs: " + string.Join(", ", Names) + "\n"
        + "With no verb the host serves the API and runs its workers; a verb with wrong arguments prints its own usage and exits 2.";
}
