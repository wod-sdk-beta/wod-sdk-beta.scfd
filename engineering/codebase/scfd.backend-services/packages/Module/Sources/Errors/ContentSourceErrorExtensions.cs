using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;

/// <summary>Extends content source writes with the errors of violated constraints.</summary>
internal static class ContentSourceErrorExtensions
{
    /// <summary>Maps a violated constraint of the content sources table to its error.</summary>
    /// <param name="exception">The server's refusal of a write.</param>
    /// <returns>The error, or null when the exception must propagate.</returns>
    public static AppError? ToContentSourceError(this PostgresException exception)
    {
        // PostgreSQL names the same index for other failures, such as a value too long to index.
        return (exception.SqlState, exception.ConstraintName) switch
        {
            (PostgresErrorCodes.UniqueViolation, ContentSourceEntityConfiguration.AddressConstraint) =>
                ContentSourceSyncErrors.RangeAddressTaken(),
            (PostgresErrorCodes.ForeignKeyViolation, ContentSourceEntityConfiguration.PublisherConstraint) =>
                ContentSourceSyncErrors.RangePublisherNotStored(),
            _ => null,
        };
    }
}
