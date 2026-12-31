using System.Text.Json.Nodes;
using Npgsql;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>Reads a test database as one fingerprint per table, so a test can prove no row was written.</summary>
internal static class SchemaSnapshot
{
    /// <summary>Fingerprints tables of the <c>scfd</c> schema by every row's text and <c>xmin</c>.</summary>
    /// <param name="connectionString">The test database.</param>
    /// <param name="tables">The tables to read, or none for every table of the schema.</param>
    /// <returns>The row count and the hash of the rows' text and <c>xmin</c>, per table.</returns>
    internal static async Task<IReadOnlyDictionary<string, string>> TakeAsync(string connectionString, params string[] tables)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var names = tables.Length > 0 ? tables : await GetAllTablesAsync(connection);
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            await using var command = new NpgsqlCommand($"""
                SELECT count(*) || ':' || coalesce(md5(string_agg(t.xmin::text || t::text, E'\n' ORDER BY t::text, t.xmin::text)), '-')
                FROM scfd."{name}" t
                """, connection);
            snapshot[name] = (string)(await command.ExecuteScalarAsync())!;
        }

        return snapshot;
    }

    /// <summary>Reads one row as the database renders it, column by column.</summary>
    /// <param name="connectionString">The test database.</param>
    /// <param name="sql">A query of one row, selecting <c>to_jsonb(t)</c> from a table aliased <c>t</c>.</param>
    internal static async Task<JsonObject> RowAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return JsonNode.Parse((string)(await command.ExecuteScalarAsync())!)!.AsObject();
    }

    /// <summary>Names the columns whose value differs between two reads of one row.</summary>
    /// <param name="before">The row before.</param>
    /// <param name="after">The row after.</param>
    internal static string[] ChangedColumns(JsonObject before, JsonObject after) =>
    [
        .. before.Select(column => column.Key).Union(after.Select(column => column.Key))
            .Where(name => !JsonNode.DeepEquals(before[name], after[name])).Order(StringComparer.Ordinal),
    ];

    private static async Task<string[]> GetAllTablesAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand("""
            SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'scfd' AND c.relkind IN ('r', 'p') AND NOT c.relispartition ORDER BY c.relname
            """, connection);
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            names.Add(reader.GetString(0));

        return [.. names];
    }
}
