using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Traces an exception for a log without its text, and tells apart the engine's store failures.</summary>
internal static class EngineExceptions
{
    /// <summary>Returns where the exception was thrown, and the name and place of each exception inside it.</summary>
    internal static string TraceOf(Exception error)
    {
        return error.InnerException is { } inner
            ? $"{error.StackTrace}\n ---> {ExceptionNames.NameOf(inner)}\n{TraceOf(inner)}"
            : error.StackTrace ?? string.Empty;
    }

    /// <summary>Tells whether PostgreSQL rejected the data itself: SQLSTATE class 22 or 23, or 54000.</summary>
    /// <remarks>54000 is a value too long for a unique index, which a retry would only send again.</remarks>
    internal static bool IsRejectedData(Exception error)
    {
        return error
            is PostgresException { SqlState: ['2', '2' or '3', ..] or PostgresErrorCodes.ProgramLimitExceeded };
    }
}
