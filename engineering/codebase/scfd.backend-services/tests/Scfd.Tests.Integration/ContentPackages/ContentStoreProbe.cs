using Npgsql;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Reads and edits the content tables of a test database with plain SQL, outside the module.</summary>
internal static class ContentStoreProbe
{
    private static readonly string[] Tables =
    [
        "content_publishers", "content_sources", "content_source_categories", "content_source_settings", "catalog_sources",
    ];

    /// <summary>Runs one statement.</summary>
    /// <param name="connectionString">The test database.</param>
    /// <param name="sql">The statement, with <c>@name</c> parameters.</param>
    /// <param name="parameters">The parameters' values by name, without the <c>@</c>.</param>
    internal static async Task ExecuteAsync(
        string connectionString,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(connectionString);
        await using var command = Command(connection, sql, parameters);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Runs one query that answers one value.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="connectionString">The test database.</param>
    /// <param name="sql">The query, with <c>@name</c> parameters.</param>
    /// <param name="parameters">The parameters' values by name, without the <c>@</c>.</param>
    internal static async Task<T> ScalarAsync<T>(
        string connectionString,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(connectionString);
        await using var command = Command(connection, sql, parameters);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Reads every row of the content tables as JSON, one line per row, sorted.</summary>
    /// <param name="connectionString">The test database.</param>
    internal static async Task<string[]> AllRowsAsync(string connectionString)
    {
        return await ReadAsync(connectionString, Tables, table => $"SELECT '{table}|' || row_to_json(t)::text FROM scfd.{table} t");
    }

    /// <summary>Reads every row of the content tables with its <c>xmin</c>, so a rewrite of equal values shows.</summary>
    /// <param name="connectionString">The test database.</param>
    internal static async Task<string[]> AllRowVersionsAsync(string connectionString)
    {
        return await ReadAsync(connectionString, Tables, RowVersions);
    }

    /// <summary>Reads every row of the whole <c>scfd</c> schema with its <c>xmin</c>, one line per row, sorted.</summary>
    /// <param name="connectionString">The test database.</param>
    internal static async Task<string[]> SchemaRowVersionsAsync(string connectionString)
    {
        var tables = await ScalarAsync<string[]>(connectionString, """
            SELECT array_agg(c.relname::text) FROM pg_class c
            WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('r', 'p') AND NOT c.relispartition
            """);

        return await ReadAsync(connectionString, tables, RowVersions);
    }

    /// <summary>Reads the rows one registry owns with their <c>xmin</c>, as sorted lines, its switch included.</summary>
    /// <param name="connectionString">The test database.</param>
    /// <param name="publisherKey">The registry's publisher key.</param>
    /// <param name="sourceKey">The registry's source key.</param>
    /// <param name="catalogKey">The catalog key an operator switched.</param>
    internal static async Task<string[]> RowVersionsOwnedByAsync(
        string connectionString,
        string publisherKey,
        string sourceKey,
        string catalogKey)
    {
        var filters = new Dictionary<string, string>
        {
            ["content_publishers"] = $"t.key = '{publisherKey}'",
            ["content_sources"] = $"t.key = '{sourceKey}'",
            ["content_source_categories"] = $"t.content_source_key = '{sourceKey}'",
            ["content_source_settings"] = $"t.content_source_id IN (SELECT id FROM scfd.content_sources WHERE key = '{sourceKey}')",
            ["catalog_sources"] = $"t.key = '{catalogKey}'",
        };

        return await ReadAsync(connectionString, Tables, table => $"{RowVersions(table)} WHERE {filters[table]}");
    }

    private static string RowVersions(string table)
    {
        return $"SELECT '{table}|' || t.xmin::text || '|' || row_to_json(t)::text FROM scfd.{table} t";
    }

    private static async Task<string[]> ReadAsync(
        string connectionString,
        string[] tables,
        Func<string, string> queryOf)
    {
        List<string> lines = [];
        await using var connection = await OpenAsync(connectionString);
        foreach (var table in tables)
        {
            await using var command = new NpgsqlCommand(queryOf(table), connection);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                lines.Add(reader.GetString(0));
        }

        return [.. lines.Order(StringComparer.Ordinal)];
    }

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();

        return connection;
    }

    private static NpgsqlCommand Command(
        NpgsqlConnection connection,
        string sql,
        (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);

        return command;
    }
}
