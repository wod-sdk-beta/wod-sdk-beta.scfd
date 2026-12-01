using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using WoW.Two.Sdk.Beta.Be.Meta;

namespace Scfd.Api;

/// <summary>Holds the host's own verbs and answers the process arguments through <see cref="ServiceHost"/>, so a mistyped verb
/// never serves and a store error never aborts: a first word that names no verb exits 2 before any host is built, <c>help</c>
/// lists the verbs, and every host verb runs behind <see cref="GuardAsync"/>.</summary>
/// <remarks>
///   - a verb is the first argument, matched exactly; a first argument that starts with <c>-</c> or <c>/</c> or holds <c>=</c> is a
///     host setting (a test host passes <c>--environment=Development</c>), and with no argument at all the host serves, as before
///   - any other first word that names no verb writes <c>Unknown verb '…'</c> and the verb list to stderr and exits 2; no host is
///     built, so nothing is served, no worker starts and the database is never opened
///   - <c>help</c>, <c>--help</c> and <c>-h</c> write the verb list to stdout and exit 0
///   - a store error a host verb lets through (a <see cref="DbException"/>, a <see cref="DbUpdateException"/> or a
///     <see cref="TimeoutException"/>) is one stderr line naming the verb and the error, with no stack trace, and exit code 1; any
///     other exception still escapes, so a bug stays loud
///   - a cancelled verb exits 130 only through the test overload of <c>RunAsync</c>, whose token reaches the verb; the process
///     overload passes <see cref="CancellationToken.None"/> to <see cref="ServiceHost"/>, so a deployed verb is never cancelled this way
///   - the unknown-word check stands in for core: drop it once <see cref="ServiceHost"/> refuses a bare unknown word itself
/// </remarks>
/// <example>
/// <code>
/// return await new VerbGuard()
///     .Add(PipelinesVerb.Name, (services, verb, ct) => PipelinesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct))
///     .RunAsync(args, builder => builder.Configure(), app => app.ConfigureAsync());
/// </code>
/// </example>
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

    /// <summary>Gets every verb the host answers, in the order <c>help</c> lists them: its own, then the built-in <c>migrate</c> and
    /// <c>config</c>, then <c>help</c>.</summary>
    public IReadOnlyList<string> Names => [.. _verbs.Select(verb => verb.Name), .. ServiceVerbs.BuiltIn, HelpVerb];

    /// <summary>Adds a verb that runs on the built host's services without serving, behind <see cref="GuardAsync"/>.</summary>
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

    /// <summary>Answers an unknown verb or <c>help</c>, else runs <see cref="ServiceHost"/> over the process console: a verb, or a
    /// serving boot.</summary>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureBuilder">Configures the application builder (services).</param>
    /// <param name="configureApp">Runs startup tasks, then configures middleware and endpoints; only a serving boot calls it.</param>
    /// <returns>The exit code: 2 for an unknown verb, else <see cref="ServiceHost"/>'s.</returns>
    public Task<int> RunAsync(string[] args, Action<WebApplicationBuilder> configureBuilder, Func<WebApplication, Task> configureApp) =>
        Answer(args, Console.Out, Console.Error) is { } exit
            ? Task.FromResult(exit)
            : ServiceHost.RunAsync(args, configureBuilder, configureApp, Register);

    /// <summary>Answers an unknown verb or <c>help</c>, else runs <see cref="ServiceHost"/>, writing every verb's output to the given
    /// streams instead of the process console.</summary>
    /// <remarks>For tests: <paramref name="ct"/> cancels a verb or stops a serving host.</remarks>
    /// <param name="args">The process arguments.</param>
    /// <param name="configureBuilder">Configures the application builder (services).</param>
    /// <param name="configureApp">Runs startup tasks, then configures middleware and endpoints; only a serving boot calls it.</param>
    /// <param name="output">Standard output for a verb.</param>
    /// <param name="error">Standard error for a verb.</param>
    /// <param name="ct">Token to cancel a verb or to stop a serving host.</param>
    /// <returns>The exit code: 2 for an unknown verb, else <see cref="ServiceHost"/>'s.</returns>
    public Task<int> RunAsync(string[] args, Action<WebApplicationBuilder> configureBuilder, Func<WebApplication, Task> configureApp,
        TextWriter output, TextWriter error, CancellationToken ct) =>
        Answer(args, output, error) is { } exit
            ? Task.FromResult(exit)
            : ServiceHost.RunAsync(args, configureBuilder, configureApp, Register, output, error, ct);

    /// <summary>Runs one verb and turns a store error it lets through into exit code 1, and a cancellation of
    /// <paramref name="ct"/> into 130, each with one stderr line and no stack trace.</summary>
    /// <remarks>Only the test overload of <c>RunAsync</c> hands a cancellable <paramref name="ct"/> here; the process overload
    /// passes <see cref="CancellationToken.None"/>, so a deployed verb never exits 130.</remarks>
    /// <param name="name">The verb's name, which leads the stderr line.</param>
    /// <param name="run">Runs the verb.</param>
    /// <param name="error">Standard error.</param>
    /// <param name="ct">The token that cancels the verb: <see cref="CancellationToken.None"/> in the deployed process.</param>
    /// <returns>The verb's exit code, 1 after a store error or, through the test overload only, 130 after a cancellation.</returns>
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

    /// <summary>Answers <c>--help</c> and an unknown first word; null hands the arguments to <see cref="ServiceHost"/>.</summary>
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

        error.WriteLine($"Unknown verb '{first}'; nothing was started.");
        error.WriteLine(Help());
        return UsageExitCode;
    }

    private string Help() =>
        "Usage: dotnet Scfd.Api.dll [<verb> [arguments]]\n"
        + "Verbs: " + string.Join(", ", Names) + "\n"
        + "With no verb the host serves the API and runs its workers; a verb with wrong arguments prints its own usage and exits 2.";
}
