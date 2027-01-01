using System.Globalization;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke.Parsers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Migrations;

/// <summary>Each file over rows in every table and column: run twice, rolled back and applied again.</summary>
public sealed class SchemaRollbackTests : IAsyncLifetime
{
    private const string Set = ScfdModuleConstants.MigrationSetName;

    /// <summary>Gets the rows that stand once a file has applied, by label; later files run over them.</summary>
    internal static IReadOnlyDictionary<string, string> RowsAfterApply { get; } = new Dictionary<string, string>
    {
        ["019-resource-usage"] = File.ReadAllText(Path.Combine(ApprovedFile.Folder, "Seeds", "rows-at-019.sql")),
    };

    private static IReadOnlyList<string> Names => ScfdTestMigrations.Names;

    private readonly ThroughBroker _release = new(Names[0]);
    private TestDatabase _database = null!;
    private NpgsqlDataSource _data = null!;
    private ServiceProvider _services = null!;

    private IMigrationRunnerService Runner => _services.GetRequiredService<IMigrationSetRegistry>().GetRunner(Set);

    public async Task InitializeAsync()
    {
        _database = (await PostgresServer.SharedAsync()).NewDatabase("rollbacks");
        _data = NpgsqlDataSource.Create(_database);
        var collection = new ServiceCollection().AddLogging();
        collection.AddKeyedSingleton<IDbConnectionFactory>(Set, (_, _) => new DataSourceConnectionFactory(_data));
        collection.AddDatabaseBespokeMigrationSet(Set, _ => _release);
        collection.Configure<MigrationOptions>(Set, options => options.AllowRollback = true);
        _services = collection.BuildServiceProvider();
        await _services.GetRequiredKeyedService<IMigrationDialect>(Set).EnsureDatabaseExistsAsync(_database);
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _data.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task EachFile_ShouldRunTwiceAndRollBackToTheLevelBelow_WhenRowsStandInEveryColumn()
    {
        var forward = new List<List<SchemaLine>>();
        var fresh = await SchemaDump.ReadAsync(_database);

        foreach (var name in Names)
        {
            await ApplyAsync(name);
            if (RowsAfterApply.TryGetValue(name, out var rowsSql))
                await ExecuteAsync(rowsSql);
            forward.Add(await SchemaDump.ReadAsync(_database));
        }

        var rows = await ReadRowsAsync();
        (await UnfilledAsync(rows)).Should().BeEmpty("a rollback is tried on nothing where no row stands, so give it rows under Seeds/");

        var report = new Dictionary<string, List<string>>();
        var schema = forward[^1];

        for (var at = Names.Count - 1; at >= 0; at--)
        {
            string name = Names[at];
            var below = at > 0 ? forward[at - 1] : fresh;
            var added = Added(below, forward[at]);
            // What already differed from the forward run came from a later file's rollback and is listed there.
            var standing = SchemaDump.Differences(forward[at], schema).ToHashSet(StringComparer.Ordinal);
            var found = report[name] = [];

            IEnumerable<string> News(
                IEnumerable<SchemaLine> expected,
                List<SchemaLine> read,
                string what)
            {
                return SchemaDump.Differences(expected, read).Where(line => !standing.Contains(line)).Select(line => what + " " + line);
            }

            await RunAsync(name, "Apply");
            found.AddRange(News(forward[at], await SchemaDump.ReadAsync(_database), "a second apply gives"));
            found.AddRange(Lost(rows, await ReadRowsAsync(), []).Select(line => "after a second apply " + line));

            await RollbackAsync(at);
            var lowered = await SchemaDump.ReadAsync(_database);
            found.AddRange(News(below, lowered, "the rollback leaves"));
            await RunAsync(name, "Rollback");
            found.AddRange(SchemaDump.Differences(lowered, await SchemaDump.ReadAsync(_database)).Select(line => "a second rollback gives " + line));

            await ApplyAsync(name);
            found.AddRange(News(forward[at], await SchemaDump.ReadAsync(_database), "applying again gives"));
            found.AddRange(Lost(rows, await ReadRowsAsync(), added));

            await RollbackAsync(at);
            schema = await SchemaDump.ReadAsync(_database);
            rows = await ReadRowsAsync();
        }

        ApprovedFile.Verify("rollbacks.txt", [.. Names.Where(name => report[name].Count > 0)
            .SelectMany(name => report[name].Select(line => new SchemaLine(name, "  " + line)).Prepend(new SchemaLine(name, name)))]);

        // The whole set down and up again in one run each, as an operator runs them.
        _release.Last = Names[^1];
        (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Names);
        (await Runner.RollbackAsync(0, CancellationToken.None)).ValueOrThrow().Should().Equal(Names.Reverse());
        SchemaDump.Differences(schema, await SchemaDump.ReadAsync(_database)).Should().BeEmpty();
        (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Names);
        SchemaDump.Differences(forward[^1], await SchemaDump.ReadAsync(_database)).Should().BeEmpty();
        var status = (await Runner.GetStatusAsync(CancellationToken.None)).ValueOrThrow();
        status.Applied.Select(migration => migration.Ordinal).Should().Equal(Names.Select(name => int.Parse(name[..3], CultureInfo.InvariantCulture)));
        status.Pending.Should().BeEmpty();
        status.Drifted.Should().BeEmpty();
    }

    /// <summary>Gets what a migration added when it took nothing away, which its rollback may drop.</summary>
    /// <remarks>A table or <c>table.column</c>. A rename, move or drop counts nothing as added.</remarks>
    private static HashSet<string> Added(List<SchemaLine> below, List<SchemaLine> applied)
    {
        static HashSet<string> Parts(List<SchemaLine> lines)
        {
            return lines.Where(line => line.Object.StartsWith("table ", StringComparison.Ordinal))
                .Select(line => line.Line.StartsWith("  column ", StringComparison.Ordinal)
                    ? $"{line.Object["table ".Length..]}.{line.Line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]}"
                    : line.Object["table ".Length..])
                .ToHashSet(StringComparer.Ordinal);
        }

        var before = Parts(below);
        var after = Parts(applied);

        return before.IsSubsetOf(after) ? [.. after.Except(before)] : [];
    }

    /// <summary>Lists, by table, the rows and values that a rerun did not keep or bring back.</summary>
    private static IEnumerable<string> Lost(
        Dictionary<string, List<Row>> before,
        Dictionary<string, List<Row>> after,
        HashSet<string> added)
    {
        foreach (var (table, held) in before.Where(pair => !added.Contains(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var now = after.GetValueOrDefault(table, []).ToLookup(row => row.Key);
            var was = held.ToLookup(row => row.Key);
            var gone = was.Sum(group => Math.Max(0, group.Count() - now[group.Key].Count()));
            var extra = now.Sum(group => Math.Max(0, group.Count() - was[group.Key].Count()));
            var changed = held.SelectMany(row => now[row.Key].Take(1).SelectMany(other => row.Values.Select(value => value.Key)
                    .Union(other.Values.Select(value => value.Key))
                    .Where(column => !added.Contains($"{table}.{column}") && !JsonNode.DeepEquals(row.Values[column], other.Values[column]))))
                .Distinct().Order(StringComparer.Ordinal).ToList();

            if (gone > 0 || extra > 0)
                yield return $"{table} loses {gone} of {held.Count} rows and gains {extra}";
            if (changed.Count > 0)
                yield return $"{table} does not get back {string.Join(", ", changed)}";
        }
    }

    /// <summary>Lists each <c>table.column</c> of the catalog that no row gives a value.</summary>
    private async Task<List<string>> UnfilledAsync(Dictionary<string, List<Row>> rows)
    {
        const string Columns = """
            SELECT n.nspname || '.' || c.relname, a.attname::text
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
            WHERE n.nspname = 'scfd' AND c.relkind IN ('r', 'p') AND NOT c.relispartition ORDER BY 1, 2
            """;
        var unfilled = new List<string>();
        await using var command = _data.CreateCommand(Columns);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var (table, column) = (reader.GetString(0), reader.GetString(1));
            if (rows[table].All(row => row.Values[column] is null))
                unfilled.Add($"{table}.{column}");
        }

        return unfilled;
    }

    /// <summary>Reads every row of every table, keyed by its primary key.</summary>
    private async Task<Dictionary<string, List<Row>>> ReadRowsAsync()
    {
        const string Tables = """
            SELECT n.nspname || '.' || c.relname, ARRAY(
                SELECT a.attname::text FROM pg_index i
                JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = ANY(i.indkey)
                WHERE i.indrelid = c.oid AND i.indisprimary ORDER BY a.attname)
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname IN ('scfd', 'public') AND c.relkind IN ('r', 'p') AND NOT c.relispartition
                AND c.relname NOT LIKE '%\_migration\_history%'
            """;
        var keys = new Dictionary<string, string[]>();

        await using (var command = _data.CreateCommand(Tables))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                keys.Add(reader.GetString(0), reader.GetFieldValue<string[]>(1));

        var rows = keys.Keys.ToDictionary(table => table, _ => new List<Row>());

        if (keys.Count == 0)
            return rows;

        await using var read = _data.CreateCommand(string.Join(" UNION ALL ", keys.Keys.Select(table => $"SELECT '{table}', to_jsonb(t)::text FROM {table} t")));
        await using var values = await read.ExecuteReaderAsync();
        while (await values.ReadAsync())
        {
            var table = values.GetString(0);
            var row = JsonNode.Parse(values.GetString(1))!.AsObject();
            var key = keys[table].Length == 0 ? values.GetString(1) : string.Join('|', keys[table].Select(column => row[column]?.ToJsonString()));
            rows[table].Add(new Row(key, row));
        }

        return rows;
    }

    private async Task ApplyAsync(string name)
    {
        _release.Last = name;
        (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(name);
    }

    private async Task RollbackAsync(int at)
    {
        var target = at == 0 ? 0 : int.Parse(Names[at - 1][..3], CultureInfo.InvariantCulture);
        (await Runner.RollbackAsync(target, CancellationToken.None)).ValueOrThrow().Should().Equal(Names[at]);
    }

    /// <summary>Runs one of a file's scripts beside the history, as a rerun after an interrupted run does.</summary>
    private async Task RunAsync(string name, string script)
    {
        using var stream = typeof(ScfdModuleAssembly).Assembly.GetManifestResourceStream($"Migrations/{name}/{script}.sql")!;
        using var reader = new StreamReader(stream);

        foreach (var statement in new SqlStatementParser().Parse(await reader.ReadToEndAsync()))
            await FluentActions.Awaiting(() => ExecuteAsync(statement)).Should().NotThrowAsync("{0}/{1}.sql runs again", name, script);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _data.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Represents a stored row by its primary key and its values.</summary>
    /// <param name="Key">The primary key's values, joined.</param>
    /// <param name="Values">Every column's value.</param>
    private sealed record Row(string Key, JsonObject Values);

    /// <summary>Reads the embedded migrations through one name, as the release that shipped it last did.</summary>
    /// <param name="last">The last migration the release shipped, such as <c>012-captures</c>.</param>
    private sealed class ThroughBroker(string last) : IMigrationBroker
    {
        private readonly EmbeddedResourceMigrationBroker _embedded = new(typeof(ScfdModuleAssembly).Assembly);

        public string Last { get; set; } = last;

        public Result<IReadOnlyList<RawMigration>> Read()
        {
            return _embedded.Read() switch
            {
                Result<IReadOnlyList<RawMigration>>.Success success => Result<IReadOnlyList<RawMigration>>.Ok(
                    success.Value.Where(migration => string.CompareOrdinal(migration.Name, Last) <= 0).ToList()),
                var failure => failure,
            };
        }
    }
}
