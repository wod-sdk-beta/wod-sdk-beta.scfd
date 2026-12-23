using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration;

/// <summary>Reads how PostgreSQL runs one of the module's statements when an index can serve it.</summary>
internal static class QueryPlan
{
    /// <summary>Plans a statement with sequential scans off, so a small table does not hide a missing index.</summary>
    /// <param name="connectionString">The migrated database.</param>
    /// <param name="sql">The module's statement.</param>
    /// <param name="values">The statement's parameters.</param>
    /// <returns>The plan's lines as one text.</returns>
    internal static async Task<string> ReadAsync(string connectionString, string sql, params (string Name, object? Value)[] values)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync(null, "SET enable_seqscan = off", CancellationToken.None);
        await using var command = connection.Command(null, "EXPLAIN " + sql, values);
        await using var reader = await command.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await reader.ReadAsync())
            lines.Add(reader.GetString(0));

        return string.Join('\n', lines);
    }
}
