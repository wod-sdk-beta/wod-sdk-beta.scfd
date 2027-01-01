using Npgsql;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Locks;

/// <summary>Names an advisory lock by texts the server hashes, so every host derives one key from one name.</summary>
public sealed record AdvisoryLockKey
{
    private readonly int? _keyClass;
    private readonly string? _space;
    private readonly string _name;

    private AdvisoryLockKey(
        int? keyClass,
        string? space,
        string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (_keyClass, _space, _name) = (keyClass, space, name);
    }

    /// <summary>Returns the 64-bit key <c>hashtextextended(name, 0)</c>.</summary>
    /// <param name="name">The lock's name, such as <c>orders:numbering</c>.</param>
    /// <returns>The key.</returns>
    public static AdvisoryLockKey Named(string name)
    {
        return new(null, null, name);
    }

    /// <summary>Returns the two-part key of a fixed class and <c>hashtext(name)</c>.</summary>
    /// <param name="keyClass">The class, which keeps these names apart from every other lock.</param>
    /// <param name="name">The name within the class.</param>
    /// <returns>The key.</returns>
    public static AdvisoryLockKey InClass(int keyClass, string name)
    {
        return new(keyClass, null, name);
    }

    /// <summary>Returns the two-part key <c>hashtext(space), hashtext(name)</c>.</summary>
    /// <param name="space">The text that names the class.</param>
    /// <param name="name">The name within the space.</param>
    /// <returns>The key.</returns>
    public static AdvisoryLockKey InSpace(string space, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(space);

        return new(null, space, name);
    }

    /// <summary>Gets one statement that takes the lock until the transaction ends, for a key a constant names.</summary>
    /// <remarks>It holds the name as a literal; for a name from input call <see cref="AdvisoryLockExtensions"/>.</remarks>
    public string TransactionLockSql => $"SELECT pg_advisory_xact_lock({Literals})";

    /// <summary>Gets one statement that returns false where <see cref="TransactionLockSql"/> would wait.</summary>
    public string TryTransactionLockSql => $"SELECT pg_try_advisory_xact_lock({Literals})";

    private string Literals =>
        _keyClass is { } keyClass ? $"{keyClass.ToString(System.Globalization.CultureInfo.InvariantCulture)}, hashtext({Literal(_name)})"
        : _space is { } space ? $"hashtext({Literal(space)}), hashtext({Literal(_name)})"
        : $"hashtextextended({Literal(_name)},0)";

    /// <summary>Creates the call of one PostgreSQL lock function on this key, the key sent as parameters.</summary>
    internal NpgsqlCommand Command(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string function)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var command = new NpgsqlCommand { Connection = connection, Transaction = transaction };
        if (_keyClass is { } keyClass)
        {
            command.CommandText = $"SELECT {function}($1, hashtext($2))";
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = keyClass });
        }
        else if (_space is { } space)
        {
            command.CommandText = $"SELECT {function}(hashtext($1), hashtext($2))";
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = space });
        }
        else
            command.CommandText = $"SELECT {function}(hashtextextended($1,0))";

        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = _name });

        return command;
    }

    private static string Literal(string value)
    {
        return $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";
    }
}
