using System.Data.Common;

namespace WoD.Sdk.Beta.Be.Foundation.Logging;

/// <summary>Names an exception for a log line or a stored message without its text, which can hold input.</summary>
public static class ExceptionNames
{
    /// <summary>Returns the exception's type name, with the SQLSTATE of a database error.</summary>
    /// <param name="error">The exception.</param>
    /// <returns>The name, such as <c>PostgresException 53100</c>.</returns>
    public static string NameOf(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return error is DbException { SqlState: { } state } ? $"{error.GetType().Name} {state}" : error.GetType().Name;
    }
}
