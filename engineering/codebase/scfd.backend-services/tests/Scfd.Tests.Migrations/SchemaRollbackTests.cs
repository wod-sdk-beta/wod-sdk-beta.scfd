using System.Globalization;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Migrations;

/// <summary>Every migration rolled back and applied again over standing rows, the newest first.</summary>
public sealed class SchemaRollbackTests : IAsyncLifetime
{
    private const string Set = ScfdModuleConstants.MigrationSetName;

    private static IReadOnlyList<string> Names => ScfdTestMigrations.Names;

    // The rows that stand once a migration has applied; a later migration runs over them.
    private static readonly Dictionary<string, string> RowsAfterApply = new()
    {
        ["108-subject-name-index"] = File.ReadAllText(Path.Combine(ApprovedFile.Folder, "Seeds", "rows-at-108.sql")),
        ["112-category-declaration"] = "UPDATE scfd.content_source_categories SET category_set_key = 'categories', route = NULL WHERE external_key = 'transport'",
        ["113-host-pause-challenge-type"] = "UPDATE scfd.host_state SET pause_challenge_type = 'captcha'",
    };

    // The rows that stand once a migration is rolled back: its rollback makes these tables again, empty.
    private static readonly Dictionary<string, string> RowsAfterRollback = new()
    {
        ["061-drop-post-embeddings"] = """
            INSERT INTO scfd.post_embeddings(post_id,model,content_hash,embedding)
            SELECT id,'example/embedder',decode(repeat('09',32),'hex'),'{0.5,0.25}' FROM scfd.posts ORDER BY id LIMIT 1
            """,
        ["043-drop-source-scopes"] = """
            INSERT INTO scfd.source_scopes(id,source_id,host,path_prefix,created_at)
            SELECT '23000000-0000-7000-8000-000000000001',id,'www.olx.uz','/flats','2026-11-01Z' FROM scfd.sources ORDER BY id LIMIT 1
            """,
    };

    private readonly MigrationTests.ThroughBroker release = new(Names[0]);
    private TestDatabase connectionString = null!;
    private NpgsqlDataSource data = null!;
    private ServiceProvider services = null!;

    private IMigrationRunnerService Runner => services.GetRequiredService<IMigrationSetRegistry>().GetRunner(Set);

    public async Task InitializeAsync()
    {
        connectionString = (await PostgresServer.SharedAsync()).NewDatabase("rollbacks");
        data = NpgsqlDataSource.Create(connectionString);
        var collection = new ServiceCollection().AddLogging();
        collection.AddKeyedSingleton<IDbConnectionFactory>(Set, (_, _) => new DataSourceConnectionFactory(data));
        collection.AddDatabaseBespokeMigrationSet(Set, _ => release);
        collection.Configure<MigrationOptions>(Set, options => options.AllowRollback = true);
        services = collection.BuildServiceProvider();
        await services.GetRequiredKeyedService<IMigrationDialect>(Set).EnsureDatabaseExistsAsync(connectionString);
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await data.DisposeAsync();
        await connectionString.DisposeAsync();
    }

    [Fact]
    public async Task Rollback_ShouldLoseOnlyWhatIsApproved_WhenEachMigrationIsRolledBackAndAppliedAgainOverRows()
    {
        var forward = new List<List<SchemaLine>>();
        var fresh = await SchemaDump.ReadAsync(connectionString);

        foreach (var name in Names)
        {
            await ApplyAsync(name);
            if (RowsAfterApply.TryGetValue(name, out var rowsSql))
                await ExecuteAsync(rowsSql);
            forward.Add(await SchemaDump.ReadAsync(connectionString));
        }

        var report = new Dictionary<string, List<string>>();
        var schema = forward[^1];
        var rows = await ReadRowsAsync();

        for (var at = Names.Count - 1; at >= 0; at--)
        {
            string name = Names[at];
            var below = at > 0 ? forward[at - 1] : fresh;
            var added = Added(below, forward[at]);
            // What already differed from the forward run came from a later migration's rollback and is listed there.
            var standing = SchemaDump.Differences(forward[at], schema).ToHashSet(StringComparer.Ordinal);

            await RollbackAsync(at);
            var lowered = await SchemaDump.ReadAsync(connectionString);
            await ApplyAsync(name);
            var redone = await SchemaDump.ReadAsync(connectionString);

            report[name] = SchemaDump.Differences(below, lowered).Where(line => !standing.Contains(line)).Select(line => "the rollback leaves " + line)
                .Concat(SchemaDump.Differences(forward[at], redone).Where(line => !standing.Contains(line)).Select(line => "applying again gives " + line))
                .Concat(Untried(schema, lowered, rows))
                .Concat(Lost(rows, await ReadRowsAsync(), added))
                .ToList();

            await RollbackAsync(at);
            if (RowsAfterRollback.TryGetValue(name, out var rowsSql))
                await ExecuteAsync(rowsSql);
            schema = await SchemaDump.ReadAsync(connectionString);
            rows = await ReadRowsAsync();
        }

        ApprovedFile.Verify("rollbacks.txt", [.. Names.Where(name => report[name].Count > 0)
            .SelectMany(name => report[name].Select(line => new SchemaLine(name, "  " + line)).Prepend(new SchemaLine(name, name)))]);
    }

    /// <summary>Gets what a migration added when it took nothing away, which its rollback may drop.</summary>
    /// <remarks>A table or <c>table.column</c>. A rename, move or drop counts nothing as added.</remarks>
    private static HashSet<string> Added(List<SchemaLine> below, List<SchemaLine> applied)
    {
        static HashSet<string> Parts(List<SchemaLine> lines) => lines.Where(line => line.Object.StartsWith("table ", StringComparison.Ordinal))
            .Select(line => line.Line.StartsWith("  column ", StringComparison.Ordinal)
                ? $"{line.Object["table ".Length..]}.{line.Line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]}"
                : line.Object["table ".Length..])
            .ToHashSet(StringComparer.Ordinal);

        var before = Parts(below);
        var after = Parts(applied);

        return before.IsSubsetOf(after) ? [.. after.Except(before)] : [];
    }

    /// <summary>Lists the tables a rollback reshaped while they held no row, so it was not tried on any.</summary>
    private static IEnumerable<string> Untried(List<SchemaLine> applied, List<SchemaLine> lowered, Dictionary<string, List<Row>> rows)
    {
        var after = lowered.ToLookup(line => line.Object, line => line.Line);

        return applied.GroupBy(line => line.Object, line => line.Line)
            .Where(table => table.Key.StartsWith("table ", StringComparison.Ordinal) && !table.SequenceEqual(after[table.Key]))
            .Select(table => table.Key["table ".Length..])
            .Where(table => rows.TryGetValue(table, out var held) && held.Count == 0)
            .Select(table => $"{table} is reshaped with no row in it");
    }

    /// <summary>Lists, by table, the rows and values that a rollback and a second apply did not bring back.</summary>
    private static IEnumerable<string> Lost(Dictionary<string, List<Row>> before, Dictionary<string, List<Row>> after, HashSet<string> added)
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

        await using (var command = data.CreateCommand(Tables))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                keys.Add(reader.GetString(0), reader.GetFieldValue<string[]>(1));

        var rows = keys.Keys.ToDictionary(table => table, _ => new List<Row>());

        if (keys.Count == 0)
            return rows;

        await using var read = data.CreateCommand(string.Join(" UNION ALL ", keys.Keys.Select(table => $"SELECT '{table}', to_jsonb(t)::text FROM {table} t")));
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
        release.Last = name;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None), name).Should().Equal(name);
    }

    private async Task RollbackAsync(int at)
    {
        var target = at == 0 ? 0 : int.Parse(Names[at - 1][..3], CultureInfo.InvariantCulture);
        Unwrap(await Runner.RollbackAsync(target, CancellationToken.None), Names[at]).Should().Equal(Names[at]);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = data.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    private static IReadOnlyList<string> Unwrap(Result<IReadOnlyList<string>> result, string migration) =>
        result is Result<IReadOnlyList<string>>.Success success
            ? success.Value
            : throw new Xunit.Sdk.XunitException($"{migration}: {((Result<IReadOnlyList<string>>.Failure)result).Error.Message}");

    /// <summary>Represents a stored row by its primary key and its values.</summary>
    /// <param name="Key">The primary key's values, joined.</param>
    /// <param name="Values">Every column's value.</param>
    private sealed record Row(string Key, JsonObject Values);
}
