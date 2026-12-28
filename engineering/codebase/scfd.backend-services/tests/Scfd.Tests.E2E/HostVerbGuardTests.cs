using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Scfd.Api;
using Scfd.Api.Configurations;

namespace Scfd.Tests.E2E;

/// <summary>The deployed host's <see cref="VerbGuard"/>: unknown verbs, <c>help</c>, serving and exit codes.</summary>
public sealed class HostVerbGuardTests
{
    /// <summary>Holds a database nothing listens on, so a verb that reads the store fails at once.</summary>
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1";

    [Theory]
    [InlineData("pipeline show")]
    [InlineData("Pipelines show")]
    [InlineData("serve")]
    [InlineData("helpme")]
    public async Task An_unknown_first_word_exits_2_with_every_verb_and_builds_no_host(string commandLine)
    {
        string[] args = commandLine.Split(' ');

        var run = await Run(args);

        run.Exit.Should().Be(2, run.Error);
        run.IsBuilt.Should().BeFalse("no host is built, so nothing serves, no worker starts and the database is never opened");
        run.Error.Should().Contain($"Unknown verb '{args[0]}'").And.Contain("Usage: dotnet Scfd.Api.dll");
        foreach (string verb in Program.Verbs.Names)
            run.Error.Should().Contain(verb);
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Help_lists_every_verb_on_stdout_and_exits_0_without_a_host(string word)
    {
        var run = await Run([word]);

        run.Exit.Should().Be(0, run.Error);
        run.IsBuilt.Should().BeFalse();
        run.Output.Should().Contain("Usage: dotnet Scfd.Api.dll");
        foreach (string verb in Program.Verbs.Names)
            run.Output.Should().Contain(verb);
        Program.Verbs.Names.Should().Contain(["ocharo", "marketplace", "rental-terms", "post-tags", "extract", "subjects", "processing",
            "sources", "pipelines", "subscriptions", "assets", "migrate", "config", "help"]);
        run.Error.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("--environment=Development")]
    [InlineData("--urls=http://127.0.0.1:0")]
    public async Task No_argument_or_a_host_setting_first_still_serves(string commandLine)
    {
        string[] args = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Func<Task> boot = () => Run(args);

        await boot.Should().ThrowAsync<ServedException>("the guard hands a host setting, or no argument, to the serving boot");
    }

    [Fact]
    public async Task A_bare_configuration_override_is_refused_before_the_host_is_built()
    {
        var run = await Run(["urls=http://127.0.0.1:0"]);

        run.Exit.Should().Be(2);
        run.IsBuilt.Should().BeFalse();
        run.Error.Should().Contain("--Key=value");
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("pipelines show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("pipelines active")]
    [InlineData("sources catalog")]
    [InlineData("ocharo status")]
    [InlineData("marketplace status --profile haven")]
    public async Task A_host_verb_whose_store_fails_exits_1_with_one_line_and_no_stack_trace(string commandLine)
    {
        string[] args = commandLine.Split(' ');

        var run = await Run(args);

        run.Exit.Should().Be(1, run.Error);
        run.IsBuilt.Should().BeTrue();
        run.Error.Should().StartWith(args[0]).And.NotContain("   at ", "a store error is one line, not a stack trace");
        run.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task The_guard_maps_store_errors_to_1_and_a_cancellation_to_130_and_lets_any_other_error_escape()
    {
        using var error = new StringWriter();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        // A store message can quote the connection string or a row; neither reaches the operator's terminal.
        const string leaked = "Host=db;Password=synthetic-secret";
        int connect = await VerbGuard.GuardAsync("pipelines", _ => throw new NpgsqlException($"Failed to connect with {leaked}"), error, CancellationToken.None);
        int timeout = await VerbGuard.GuardAsync("ocharo", _ => throw new TimeoutException($"Timed out reading {leaked}"), error, CancellationToken.None);
        int update = await VerbGuard.GuardAsync("marketplace",
            _ => throw new DbUpdateException("An error occurred while saving the subject changes.",
                new PostgresException($"duplicate key value\n{leaked}", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation)),
            error, CancellationToken.None);
        int cancel = await VerbGuard.GuardAsync("sources", ct => Task.FromCanceled<int>(ct), error, cancelled.Token);
        Func<Task> bug = () => VerbGuard.GuardAsync("assets", _ => throw new InvalidOperationException("A bug stays loud."), error, CancellationToken.None);

        (connect, timeout, update, cancel).Should().Be((1, 1, 1, 130));
        await bug.Should().ThrowAsync<InvalidOperationException>();
        error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Should().Equal(
            "pipelines: the store failed (NpgsqlException); check the database connection and run `migrate check`.",
            "ocharo: the store failed (TimeoutException); check the database connection and run `migrate check`.",
            "marketplace: the store failed (PostgresException 23505); check the database connection and run `migrate check`.",
            "sources: cancelled.");
    }

    [Fact]
    public async Task Guard_ShouldExitOneWithOneLine_WhenARequestTimesOut()
    {
        using var error = new StringWriter();
        // What an HttpClient throws past its own timeout; the verb's token is not cancelled.
        var timeout = new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.", new TimeoutException());

        int exit = await VerbGuard.GuardAsync("marketplace", _ => throw timeout, error, CancellationToken.None);

        exit.Should().Be(1);
        error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Should().Equal("marketplace: a request timed out.");
    }

    [Fact]
    public async Task A_verb_returns_its_own_exit_code_through_the_guard()
    {
        using var error = new StringWriter();

        (await VerbGuard.GuardAsync("pipelines", _ => Task.FromResult(2), error, CancellationToken.None)).Should().Be(2);
        error.ToString().Should().BeEmpty();
    }

    private static async Task<(int Exit, string Output, string Error, bool IsBuilt)> Run(string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        bool isBuilt = false;
        int exit = await Program.Verbs.RunAsync(args,
            builder =>
            {
                isBuilt = true;
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = Unreachable,
                    ["DatabaseSettings:ConnectionString"] = Unreachable,
                    ["Scfd:Worker:Enabled"] = "false",
                    ["Logging:LogLevel:Default"] = "Warning",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new ServedException(),
            output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString(), isBuilt);
    }

    /// <summary>Thrown where a serving boot configures the HTTP host, so a test sees the boot, no listener.</summary>
    private sealed class ServedException() : Exception("The host went on to serve.");
}
