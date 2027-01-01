using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Meta;

namespace Scfd.Tests.E2E;

/// <summary>The host's <see cref="ServiceVerbList"/>: unknown verbs, <c>help</c>, serving and the store's level.</summary>
public sealed class HostVerbGuardTests
{
    /// <summary>Holds a database nothing listens on, so a verb that reads the store fails at once.</summary>
    private const string Unreachable = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1";

    /// <summary>Every sub-command of every verb that reads the store; <c>{id}</c> and the drafts are filled per run.</summary>
    private static readonly string[] EveryCommand =
    [
        "ocharo setup", "ocharo status", "marketplace setup --profile haven", "marketplace status --profile haven",
        "rental-terms prompt --file {terms} --by synthetic",
        "post-tags prompt --file {tags}", "post-tags run --post {id}", "post-tags backfill", "post-tags report",
        "extract prompt --use-case event --file {event}", "extract run --post {id}", "extract backfill", "extract report",
        "subjects resolve --post {id}", "subjects backfill", "subjects show --id {id}", "subjects search --q fashion",
        "subjects merge --from {id} --into {id}", "subjects split --a {id} --b {id}", "subjects posts --id {id}",
        "subjects calendar --from 2027-01-01 --to 2027-02-01", "subjects report",
        "processing rerun --all-sources", "processing status", "processing status --run {id}", "processing budget",
        "processing eval-set --set synthetic --use-case post-tags",
        "sources catalog", "sources catalog on olx", "sources catalog off olx",
        "pipelines active", "pipelines hosts", "pipelines show --pipeline {id}", "pipelines run --pipeline {id}", "pipelines cancel --run {id}",
        "pipelines pause --pipeline {id}", "pipelines resume --pipeline {id}", "pipelines unpause-host example.test",
        "pipelines pace --source olx --ms 1000", "pipelines schedule --pipeline {id} --kind capture --off",
        "pipelines auto-off --pipeline {id} --after 0",
        "subscriptions list", "subscriptions show --subscription a", "subscriptions selector --subscription a",
        "subscriptions state --subscription a --state active", "subscriptions preview --subscription a",
        "subscriptions diff --subscription a --against f", "subscriptions explain --subscription a --post {id}",
        "subscriptions adopt --into a --from {id}",
        "assets report",
    ];

    [Theory]
    [InlineData("pipeline show")]
    [InlineData("Pipelines show")]
    [InlineData("serve")]
    [InlineData("helpme")]
    public async Task VerbGuard_ShouldExit2ListingEveryVerbWithoutAHost_WhenTheFirstWordIsUnknown(string commandLine)
    {
        string[] args = commandLine.Split(' ');

        var run = await Run(args);

        run.Exit.Should().Be(2, run.Error);
        run.IsBuilt.Should().BeFalse("no host is built, so nothing serves, no worker starts and the database is never opened");
        run.Error.Should().Contain($"unknown verb '{args[0]}'");
        foreach (string verb in Program.Verbs.Names)
            run.Error.Should().Contain(verb);
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Help_ShouldListEveryVerbAndExit0WithoutAHost(string word)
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
    public async Task VerbGuard_ShouldServe_WhenThereIsNoArgumentOrAHostSettingComesFirst(string commandLine)
    {
        string[] args = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Func<Task> boot = () => Run(args);

        await boot.Should().ThrowAsync<ServedException>("the guard hands a host setting, or no argument, to the serving boot");
    }

    [Fact]
    public async Task VerbGuard_ShouldExit2BeforeBuildingTheHost_WhenAConfigurationOverrideIsBare()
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
    public async Task HostVerb_ShouldExit1WithOneLineAndNoStackTrace_WhenTheStoreFails(string commandLine)
    {
        string[] args = commandLine.Split(' ');

        var run = await Run(args);

        run.Exit.Should().Be(1, run.Error);
        run.IsBuilt.Should().BeTrue();
        run.Error.Should().StartWith($"{args[0]}: the store failed (NpgsqlException)").And.NotContain("   at ", "a store error is one line, not a stack trace")
            .And.NotContain("127.0.0.1", "the error's message stays out");
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HostVerb_ShouldExit1WithOneSentenceAndWriteNothing_WhenTheStoreIsEmptyOrBehind(bool isBehind)
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("level", "UTF8");
        if (isBehind)
        {
            await MigrateAsync(database);
            await ExecuteAsync(database, "DELETE FROM scfd_migration_history WHERE ordinal = (SELECT max(ordinal) FROM scfd_migration_history)");
        }
        string before = await EarlierStoreTests.ReadAsync(database);
        using var drafts = new Drafts();

        foreach (string command in EveryCommand)
        {
            string[] args = drafts.Fill(command);

            var run = await Run(args, database);

            (run.Exit, run.Output).Should().Be((1, ""), command + Environment.NewLine + run.Error);
            run.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle(command)
                .Which.Should().StartWith($"{args[0]}: the store is behind this image (scfd").And.EndWith("; run `migrate apply` first.");
        }

        (await EarlierStoreTests.ReadAsync(database)).Should().Be(before);
        EveryCommand.Select(command => command.Split(' ')[0]).Distinct()
            .Should().BeEquivalentTo(Program.Verbs.Names.Except(["migrate", "config", "help"]), "a new verb joins the list");
    }

    [Fact]
    public async Task HostVerb_ShouldRun_WhenANewerImageMigratedTheStoreCompatibly()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("level");
        await MigrateAsync(database);
        await RecordNewerMigrationAsync(database, "expand");

        var run = await Run(["pipelines", "active"], database);

        run.Exit.Should().Be(0, run.Error);
        run.Output.Should().NotBeEmpty();
    }

    [Fact]
    public async Task HostVerb_ShouldNotSayToApply_WhenANewerImageMigratedTheStorePastThisOne()
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("level", "UTF8");
        await MigrateAsync(database);
        await RecordNewerMigrationAsync(database, "contract");

        var run = await Run(["pipelines", "active"], database);

        (run.Exit, run.Output).Should().Be((1, ""), run.Error);
        run.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle()
            .Which.Should().StartWith("pipelines: the store does not fit this image (scfd").And.EndWith("; run `migrate check`.");
    }

    [Fact]
    public async Task HostVerb_ShouldExit1WithOneSentenceAndWriteNothing_WhenARestoredStoresEventsAreAheadOfTheServer()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("restored");
        await MigrateAsync(database);
        // A dump keeps each event's transaction number; a verb's own events would then be below a subscriber's cursor.
        await ExecuteAsync(database, """
            SET session_replication_role = replica;
            INSERT INTO scfd.subject_events (tx, event_id, subject_id, subject_type, type, occurred_at)
            VALUES ((pg_current_xact_id()::text::numeric + 100000)::text::xid8, gen_random_uuid(), gen_random_uuid(), 'event', 'subject.created', now());
            RESET session_replication_role
            """);
        string before = await EarlierStoreTests.ReadAsync(database);

        foreach (string command in (string[])["subscriptions list", "sources catalog on olx", "assets report"])
        {
            string[] args = command.Split(' ');

            var run = await Run(args, database);

            (run.Exit, run.Output).Should().Be((1, ""), command + Environment.NewLine + run.Error);
            run.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle(command)
                .Which.Should().StartWith($"{args[0]}: SCFD cannot use this database: scfd.subject_events is ").And.Contain("deployment.md § Local Compose");
        }

        (await EarlierStoreTests.ReadAsync(database)).Should().Be(before);
    }

    [Theory]
    [InlineData("ocharo setup --nope")]
    [InlineData("ocharo status --nope")]
    [InlineData("marketplace setup")]
    [InlineData("rental-terms prompt")]
    [InlineData("post-tags")]
    [InlineData("post-tags run --post nope")]
    [InlineData("post-tags backfill --limit 0")]
    [InlineData("post-tags report --since nope")]
    [InlineData("extract prompt --file x")]
    [InlineData("extract run")]
    [InlineData("subjects show --id nope")]
    [InlineData("subjects calendar --from 2027-01-01")]
    [InlineData("subjects report --since 2027-01-01")]
    [InlineData("processing rerun --posts nope")]
    [InlineData("processing budget --extra x")]
    [InlineData("processing eval-set")]
    [InlineData("sources nope")]
    [InlineData("sources catalog on")]
    [InlineData("pipelines run")]
    [InlineData("subscriptions show")]
    [InlineData("assets")]
    [InlineData("assets report --sources nope")]
    public async Task HostVerb_ShouldExit2_WhenAnArgumentIsWrongAndTheStoreCannotBeReached(string command)
    {
        var run = await Run(command.Split(' '), Unreachable);

        run.Exit.Should().Be(2, run.Error);
        run.Output.Should().BeEmpty();
    }

    private static async Task MigrateAsync(string database)
    {
        var run = await Run(["migrate"], database);

        run.Exit.Should().Be(0, run.Output + run.Error);
    }

    /// <summary>Records a migration above this image's last, as a newer image's <c>migrate apply</c> would.</summary>
    private static Task RecordNewerMigrationAsync(string database, string kind)
    {
        return ExecuteAsync(database, $"""
            INSERT INTO scfd_migration_history (ordinal, version, name, checksum, applied_at, applied_by, execution_ms, kind)
            SELECT max(ordinal) + 1, 'v9.0.0', 'newer', repeat('0', 64), now(), 'deploy', 1, '{kind}' FROM scfd_migration_history
            """);
    }

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static Task<(int Exit, string Output, string Error, bool IsBuilt)> Run(string[] args)
    {
        return Run(args, Unreachable);
    }

    private static async Task<(int Exit, string Output, string Error, bool IsBuilt)> Run(string[] args, string database)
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
                    ["DB_CONNECTION"] = database,
                    ["DatabaseSettings:ConnectionString"] = database,
                    ["Scfd:Worker:Enabled"] = "false",
                    // The AI verbs refuse before they reach the store while shared AI is off.
                    ["Scfd:Processing:Ai:Enabled"] = "true",
                    ["Logging:LogLevel:Default"] = "Warning",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new ServedException(),
            output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString(), isBuilt);
    }

    /// <summary>Holds one valid prompt draft file per AI verb, so a prompt command reaches the store.</summary>
    private sealed class Drafts : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("scfd-drafts").FullName;

        public string[] Fill(string command)
        {
            return command
                .Replace("{id}", "5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11", StringComparison.Ordinal)
                .Replace("{tags}", Write("post-tags", "{{taxonomy}}", "{{text}}"), StringComparison.Ordinal)
                .Replace("{event}", Write("extract-event", "Parse.", "{{text}}"), StringComparison.Ordinal)
                .Replace("{terms}", Write("olx-rental-terms", "Extract.", "{{description}}"), StringComparison.Ordinal)
                .Split(' ');
        }

        public void Dispose()
        {
            Directory.Delete(_folder, recursive: true);
        }

        private string Write(
            string useCase,
            string system,
            string user)
        {
            string path = Path.Combine(_folder, useCase + ".json");
            File.WriteAllText(path, $$"""{"useCase":"{{useCase}}","systemTemplate":"{{system}}","userTemplate":"{{user}}"}""");

            return path;
        }
    }

    /// <summary>Thrown where a serving boot configures the HTTP host, so a test sees the boot, no listener.</summary>
    private sealed class ServedException() : Exception("The host went on to serve.");
}
