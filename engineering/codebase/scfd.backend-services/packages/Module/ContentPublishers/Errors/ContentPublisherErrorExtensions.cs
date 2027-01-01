using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;

/// <summary>Extends content publisher writes with the errors of violated constraints.</summary>
internal static class ContentPublisherErrorExtensions
{
    /// <summary>Maps a violated constraint of the content publishers table to its error.</summary>
    /// <param name="exception">The server's refusal of a write.</param>
    /// <returns>The error, or null when the exception must propagate.</returns>
    public static AppError? ToContentPublisherError(this PostgresException exception)
    {
        // PostgreSQL names the same index for other failures, such as a value too long to index.
        return (exception.SqlState, exception.ConstraintName) switch
        {
            (PostgresErrorCodes.UniqueViolation, ContentPublisherEntityConfiguration.NameIndex) =>
                ContentPublisherErrors.RangeNameTaken(),
            _ => null,
        };
    }
}
