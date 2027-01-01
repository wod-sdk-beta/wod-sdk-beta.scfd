using Microsoft.AspNetCore.Builder;

namespace WoD.Sdk.Beta.Be.Meta;

/// <summary>Holds a host's own verbs for <see cref="ServiceHost"/> and answers <c>help</c> with their names.</summary>
/// <remarks>Register every verb through it, so <c>help</c> lists them all.</remarks>
/// <example><c>new ServiceVerbList("dotnet Orders.Api.dll", "serves the API").Add("reindex", run)</c></example>
/// <param name="command">The command line that starts the host, such as <c>dotnet Orders.Api.dll</c>.</param>
/// <param name="serving">What the host does with no verb, such as <c>serves the API</c>.</param>
public sealed class ServiceVerbList(string command, string serving)
{
    /// <summary>Holds the verb that lists every verb.</summary>
    public const string HelpVerb = "help";

    private readonly List<(string Name, Action<ServiceVerbs> Register)> _verbs = [];

    /// <summary>Gets every verb the host answers, in the order <c>help</c> lists them.</summary>
    public IReadOnlyList<string> Names => [.. _verbs.Select(verb => verb.Name), .. ServiceVerbs.BuiltIn, HelpVerb];

    /// <summary>Adds a verb that runs on the built host's services, behind <see cref="ServiceVerbGuard"/>.</summary>
    /// <param name="name">The first argument that selects the verb, such as <c>reindex</c>.</param>
    /// <param name="run">Runs the verb over the host's root provider, its arguments and the streams.</param>
    /// <returns>The verbs, for chaining.</returns>
    public ServiceVerbList Add(string name, Func<IServiceProvider, ServiceVerbInvocation, CancellationToken, Task<int>> run)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(run);

        _verbs.Add((name, verbs => verbs.AddGuardedHostVerb(name, run)));
        return this;
    }

    /// <summary>Adds a verb that runs before any host is built, such as a key generator.</summary>
    /// <param name="name">The first argument that selects the verb, such as <c>keys</c>.</param>
    /// <param name="run">Runs the verb over its arguments and the streams.</param>
    /// <returns>The verbs, for chaining.</returns>
    public ServiceVerbList AddPreHost(string name, Func<ServiceVerbInvocation, CancellationToken, Task<int>> run)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(run);

        _verbs.Add((name, verbs => verbs.AddPreHostVerb(name, run)));
        return this;
    }

    /// <summary>Answers a verb, <c>help</c> included, or serves, on the process console.</summary>
    /// <param name="args">The process arguments; <c>--help</c> and <c>-h</c> read as <c>help</c>.</param>
    /// <param name="configureBuilder">Configures the application builder (services).</param>
    /// <param name="configureApp">Configures middleware and endpoints; only a serving boot calls it.</param>
    /// <returns><see cref="ServiceHost"/>'s exit code: 2 for an unknown verb.</returns>
    public Task<int> RunAsync(
        string[] args,
        Action<WebApplicationBuilder> configureBuilder,
        Func<WebApplication, Task> configureApp)
    {
        return ServiceHost.RunAsync(WithHelpVerb(args), configureBuilder, configureApp, Register);
    }

    /// <summary>Answers a verb, <c>help</c> included, or serves, on the given streams.</summary>
    /// <remarks>For tests: <paramref name="ct"/> cancels a verb or stops a serving host.</remarks>
    /// <param name="args">The process arguments; <c>--help</c> and <c>-h</c> read as <c>help</c>.</param>
    /// <param name="configureBuilder">Configures the application builder (services).</param>
    /// <param name="configureApp">Configures middleware and endpoints; only a serving boot calls it.</param>
    /// <param name="output">Standard output for a verb.</param>
    /// <param name="error">Standard error for a verb.</param>
    /// <param name="ct">Token to cancel a verb or to stop a serving host.</param>
    /// <returns><see cref="ServiceHost"/>'s exit code: 2 for an unknown verb.</returns>
    public Task<int> RunAsync(
        string[] args,
        Action<WebApplicationBuilder> configureBuilder,
        Func<WebApplication, Task> configureApp,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        return ServiceHost.RunAsync(WithHelpVerb(args), configureBuilder, configureApp, Register, output, error, ct);
    }

    private static string[] WithHelpVerb(string[] args)
    {
        return args is ["--help" or "-h", ..] ? [HelpVerb] : args;
    }

    private void Register(ServiceVerbs verbs)
    {
        foreach (var (_, register) in _verbs)
            register(verbs);
        verbs.AddPreHostVerb(HelpVerb, verb =>
        {
            verb.Output.WriteLine(Help());
            return 0;
        });
    }

    private string Help()
    {
        return $"Usage: {command} [<verb> [arguments]]\n"
            + "Verbs: " + string.Join(", ", Names) + "\n"
            + $"With no verb the host {serving}; a verb with wrong arguments prints its own usage and exits 2.";
    }
}
