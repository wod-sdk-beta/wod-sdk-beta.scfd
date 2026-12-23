using Npgsql;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Extends the SQL capability of a store connection: parameterized commands and the pool lock.</summary>
internal static class SqlExtensions
{
    /// <summary>Creates a command whose values remain parameters.</summary>
    /// <param name="connection">The connection that runs the command.</param>
    /// <param name="transaction">The transaction the command joins, or null.</param>
    /// <param name="sql">The command text.</param>
    /// <param name="values">The parameter names and values; a null value is sent as a database null.</param>
    /// <returns>The command, which the caller disposes.</returns>
    internal static NpgsqlCommand Command(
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
    internal static async Task<int> ExecuteAsync(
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
    internal static async Task<object?> ScalarAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string sql,
        CancellationToken ct,
        params (string Name, object? Value)[] values)
    {
        await using var command = connection.Command(transaction, sql, values);

        return await command.ExecuteScalarAsync(ct);
    }

    /// <summary>Serializes all post membership and subscription changes in the pool.</summary>
    /// <param name="connection">The connection that takes the lock.</param>
    /// <param name="transaction">The transaction that holds the lock until it ends.</param>
    /// <param name="ct">Cancels the wait for the lock.</param>
    /// <returns>A task that completes once the lock is held.</returns>
    internal static Task<object?> LockPostsAsync(this NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        connection.ScalarAsync(transaction, AdvisoryLocks.LockPosts, ct);

    /// <summary>Waits for a fetch host's lock; only <paramref name="ct"/> ends the wait, no command timeout.</summary>
    /// <remarks>A fetch may hold the lock for its whole deadline, longer than a command's default timeout.</remarks>
    /// <param name="connection">The connection that takes the lock.</param>
    /// <param name="transaction">The transaction that holds the lock until it ends, or null for the session.</param>
    /// <param name="host">The host to lock.</param>
    /// <param name="ct">Cancels the wait for the lock.</param>
    /// <returns>A task that completes once the lock is held.</returns>
    internal static async Task LockFetchHostAsync(
        this NpgsqlConnection connection, NpgsqlTransaction? transaction, string host, CancellationToken ct)
    {
        await using var command = connection.Command(transaction,
            transaction is null ? AdvisoryLocks.LockFetchHostSession : AdvisoryLocks.LockFetchHost, ("host", host));
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync(ct);
    }
}
