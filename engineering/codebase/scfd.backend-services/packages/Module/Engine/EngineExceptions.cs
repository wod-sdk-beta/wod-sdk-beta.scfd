using Npgsql;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Describes an exception for a log or a stored message without its text, which may quote a post.</summary>
internal static class EngineExceptions
{
    /// <summary>Returns the exception's type name, with the SQLSTATE of a PostgreSQL error.</summary>
    internal static string NameOf(Exception error) =>
        error is PostgresException { SqlState: var state } ? $"{nameof(PostgresException)} {state}" : error.GetType().Name;

    /// <summary>Returns where the exception was thrown, and the name and place of each exception inside it.</summary>
    internal static string TraceOf(Exception error) =>
        error.InnerException is { } inner ? $"{error.StackTrace}\n ---> {NameOf(inner)}\n{TraceOf(inner)}" : error.StackTrace ?? string.Empty;

    /// <summary>Tells whether PostgreSQL rejected the data itself: SQLSTATE class 22 or 23, or 54000.</summary>
    /// <remarks>54000 is a value too long for a unique index, which a retry would only send again.</remarks>
    internal static bool IsRejectedData(Exception error) =>
        error is PostgresException { SqlState: ['2', '2' or '3', ..] or PostgresErrorCodes.ProgramLimitExceeded };
}
