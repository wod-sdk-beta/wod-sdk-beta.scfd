using Npgsql;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Names an exception for a log or a stored message without its text, which may quote a post.</summary>
internal static class EngineExceptions
{
    /// <summary>Returns the exception's type name, with the SQLSTATE of a PostgreSQL error.</summary>
    internal static string NameOf(Exception error) =>
        error is PostgresException { SqlState: var state } ? $"{nameof(PostgresException)} {state}" : error.GetType().Name;

    /// <summary>Tells whether PostgreSQL rejected the data itself: SQLSTATE class 22 or 23.</summary>
    internal static bool IsRejectedData(Exception error) => error is PostgresException { SqlState: ['2', '2' or '3', ..] };
}
