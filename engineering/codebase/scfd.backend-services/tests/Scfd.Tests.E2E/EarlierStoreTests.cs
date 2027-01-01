using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;

namespace Scfd.Tests.E2E;

/// <summary>A database an earlier release filled: every verb and start says so on one line and writes nothing.</summary>
public sealed class EarlierStoreTests
{
    private const string Reason = "this version starts a new schema and needs an empty database";

    /// <summary>What an earlier release left: its set's name, how far it came, and the schema its tables sit in.</summary>
    public static TheoryData<string, int, string> Stores => new()
    {
        { "scfd", 117, "scfd" },
        { "scfd", 40, "scfd" },
        { "scfd", 1, "public" },
        { "harvest", 31, "public" },
        // Tables whose journal was lost, as after a restore of the scfd schema alone.
        { "scfd", 0, "scfd" },
    };

    [Theory]
    [MemberData(nameof(Stores))]
    public async Task Migrate_ShouldRefuseOnOneLineAndWriteNothing_WhenAnEarlierReleaseFilledTheDatabase(
        string set,
        int level,
        string schema)
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("earlier", "UTF8");
        await FillAsync(database, set, level, schema);
        string before = await ReadAsync(database);
        var settings = Settings(database);

        // Repair would stamp this set's checksums on the earlier rows, and apply would then build on tables that are not its own.
        string name = new NpgsqlConnectionStringBuilder(database).Database!;
        foreach (string[] verb in (string[][])[["check"], ["plan"], ["apply"], ["apply", "--dry-run"], ["repair", "--set", "scfd", "--confirm", name]])
        {
            var run = await RunAsync(["migrate", .. verb], settings);

            run.Exit.Should().NotBe(0, string.Join(' ', verb));
            string[] lines = [.. (run.Output + "\n" + run.Error).Split('\n').Where(line => !line.StartsWith("migrate-result ", StringComparison.Ordinal)
                && line.Contains(Reason, StringComparison.Ordinal))];
            lines.Should().ContainSingle(run.Output + run.Error).Which.Should().Contain("nothing in it was changed");
            run.Output.Split('\n').Last(line => line.StartsWith("migrate-result ", StringComparison.Ordinal)).Should().Contain("refused").And.Contain(Reason);
        }

        (await ReadAsync(database)).Should().Be(before);
    }

    [Theory]
    [MemberData(nameof(Stores))]
    public async Task Start_ShouldRefuseOnOneLineAndWriteNothing_WhenAnEarlierReleaseFilledTheDatabase(
        string set,
        int level,
        string schema)
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("earlier", "UTF8");
        await FillAsync(database, set, level, schema);
        string before = await ReadAsync(database);

        foreach (string? environment in (string?[])[null, "dev"])
        {
            var builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(Settings(database));
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DEPLOY_ENVIRONMENT"] = environment });
            builder.Configure();
            builder.Services.AddFakeFiles();
            await using var app = builder.Build();
            var start = () => app.ConfigureAsync();

            (await start.Should().ThrowAsync<Exception>(environment ?? "a local start")).Which.Message
                .Should().Contain(Reason).And.NotContain("\n");
        }

        (await ReadAsync(database)).Should().Be(before);
    }

    [Theory]
    [MemberData(nameof(Stores))]
    public async Task HostVerb_ShouldRefuseOnOneLineAndWriteNothing_WhenAnEarlierReleaseFilledTheDatabase(
        string set,
        int level,
        string schema)
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("earlier", "UTF8");
        await FillAsync(database, set, level, schema);
        string before = await ReadAsync(database);

        foreach (string command in (string[])["pipelines active", "sources catalog on olx", "assets report"])
        {
            string[] args = command.Split(' ');

            var run = await VerbOutput.CaptureAsync((output, error) => Program.Verbs.RunAsync(args,
                builder =>
                {
                    builder.Configuration.AddInMemoryCollection(Settings(database));
                    builder.Configure();
                    builder.Services.AddFakeFiles();
                },
                _ => throw new InvalidOperationException("A verb must never configure or start the HTTP host."),
                output, error, CancellationToken.None));

            (run.Exit, run.Output).Should().Be((1, ""), command + Environment.NewLine + run.Error);
            run.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle(command)
                .Which.Should().StartWith($"{args[0]}: Set 'scfd': {Reason}").And.Contain("nothing in it was changed");
        }

        (await ReadAsync(database)).Should().Be(before);
    }

    private static Dictionary<string, string?> Settings(string database)
    {
        return new()
        {
            ["DB_CONNECTION"] = database,
            ["Scfd:Worker:Enabled"] = "false",
        };
    }

    /// <summary>Writes the journal rows and one table of an earlier store; the labels but the first do not matter.</summary>
    private static async Task FillAsync(
        string database,
        string set,
        int level,
        string schema)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            CREATE SCHEMA IF NOT EXISTS {schema};
            CREATE TABLE {schema}.{(schema == "public" ? "harvest_tenants" : "tenants")} (id uuid PRIMARY KEY, slug text NOT NULL);
            INSERT INTO {schema}.{(schema == "public" ? "harvest_tenants" : "tenants")} VALUES (gen_random_uuid(), 'kept');
            CREATE TABLE public.{set}_migration_history (
                ordinal integer PRIMARY KEY, version varchar(64) NOT NULL, name varchar(256) NOT NULL, checksum varchar(128) NOT NULL,
                applied_at timestamptz NOT NULL, applied_by varchar(128) NOT NULL, execution_ms bigint NOT NULL);
            INSERT INTO public.{set}_migration_history
            SELECT n, 'v0.4.1', CASE n WHEN 1 THEN 'baseline' ELSE 'earlier-' || n END, md5(n::text) || md5('x' || n), '2026-11-01Z', 'startup', 1
            FROM generate_series(1, {level}) n;
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Reads every relation, column and routine outside the system schemas, and each table's rows.</summary>
    internal static async Task<string> ReadAsync(string database)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            WITH space AS (SELECT oid, nspname FROM pg_namespace WHERE nspname NOT LIKE 'pg\_%' AND nspname <> 'information_schema')
            SELECT concat_ws(E'\n',
                (SELECT string_agg(nspname, ',' ORDER BY nspname) FROM space),
                (SELECT string_agg(extname, ',' ORDER BY extname) FROM pg_extension),
                (SELECT string_agg(p.proname, ',' ORDER BY p.oid) FROM pg_proc p JOIN space s ON s.oid = p.pronamespace),
                (SELECT string_agg(c.oid || s.nspname || c.relname || a.attname || a.atttypid, ',' ORDER BY c.oid, a.attnum)
                    FROM pg_class c JOIN space s ON s.oid = c.relnamespace LEFT JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0),
                (SELECT string_agg(query_to_xml(format('SELECT xmin, t.* FROM %I.%I t ORDER BY 2', s.nspname, c.relname), true, false, '')::text, '' ORDER BY c.oid)
                    FROM pg_class c JOIN space s ON s.oid = c.relnamespace WHERE c.relkind = 'r'))
            """, connection);

        return (string)(await command.ExecuteScalarAsync())!;
    }

    private static Task<(int Exit, string Output, string Error)> RunAsync(string[] arguments, Dictionary<string, string?> settings)
    {
        return VerbOutput.CaptureAsync((output, error) => ServiceHost.RunAsync(arguments,
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(settings);
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new InvalidOperationException("A migrate verb must never configure or start the HTTP host."),
            null, output, error, CancellationToken.None));
    }
}
