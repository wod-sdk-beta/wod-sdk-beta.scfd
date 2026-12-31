using Npgsql;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Commands;

/// <summary>Runs hand-written SQL on a connection, with every value a parameter.</summary>
public static class NpgsqlConnectionExtensions
{
    /// <summary>Creates a command whose values remain parameters.</summary>
    /// <param name="connection">The connection that runs the command.</param>
    /// <param name="transaction">The transaction the command joins, or null.</param>
    /// <param name="sql">The command text.</param>
    /// <param name="values">The parameter names and values; a null value is sent as a database null.</param>
    /// <returns>The command, which the caller disposes.</returns>
    public static NpgsqlCommand Command(
        this NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] values)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);

        return command;
    }

    /// <summary>Executes a non-query command.</summary>
    /// <param name="connection">The connection that runs the command.</param>
    /// <param name="transaction">The transaction the command joins, or null.</param>
    /// <param name="sql">The command text.</param>
    /// <param name="ct">Cancels the command.</param>
    /// <param name="values">The parameter names and values; a null value is sent as a database null.</param>
    /// <returns>The number of rows affected.</returns>
    public static async Task<int> ExecuteAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string sql,
        CancellationToken ct,
        params (string Name, object? Value)[] values)
    {
        await using var command = connection.Command(transaction, sql, values);

        return await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Executes a scalar command.</summary>
    /// <param name="connection">The connection that runs the command.</param>
    /// <param name="transaction">The transaction the command joins, or null.</param>
    /// <param name="sql">The command text.</param>
    /// <param name="ct">Cancels the command.</param>
    /// <param name="values">The parameter names and values; a null value is sent as a database null.</param>
    /// <returns>The first column of the first row, or null without a row.</returns>
    public static async Task<object?> ScalarAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string sql,
        CancellationToken ct,
        params (string Name, object? Value)[] values)
    {
        await using var command = connection.Command(transaction, sql, values);

        return await command.ExecuteScalarAsync(ct);
    }

    /// <summary>Reads every row of a query.</summary>
    /// <param name="connection">The connection that runs the command.</param>
    /// <param name="transaction">The transaction the command joins, or null.</param>
    /// <param name="sql">The command text.</param>
    /// <param name="map">Builds a result from the reader's current row.</param>
    /// <param name="ct">Cancels the command.</param>
    /// <param name="values">The parameter names and values; a null value is sent as a database null.</param>
    /// <returns>The results in the order of the rows.</returns>
    public static async Task<List<T>> ReadAllAsync<T>(
        this NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string sql,
        Func<NpgsqlDataReader, T> map,
        CancellationToken ct,
        params (string Name, object? Value)[] values)
    {
        var rows = new List<T>();
        await using var command = connection.Command(transaction, sql, values);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add(map(reader));

        return rows;
    }
}
