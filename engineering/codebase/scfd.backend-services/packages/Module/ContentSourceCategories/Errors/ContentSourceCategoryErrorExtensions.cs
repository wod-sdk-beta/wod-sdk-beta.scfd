using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;

/// <summary>Extends content source category writes with the errors of violated constraints.</summary>
internal static class ContentSourceCategoryErrorExtensions
{
    /// <summary>Maps a violated constraint of the content source categories table to its error.</summary>
    /// <param name="exception">The server's refusal of a write.</param>
    /// <returns>The error, or null when the exception must propagate.</returns>
    public static AppError? ToContentSourceCategoryError(this PostgresException exception)
    {
        // PostgreSQL names the same index for other failures, such as a value too long to index.
        return (exception.SqlState, exception.ConstraintName) switch
        {
            (PostgresErrorCodes.UniqueViolation, ContentSourceCategoryEntityConfiguration.RouteConstraint) =>
                ContentSourceCategoryErrors.RangeRouteTaken(),
            (PostgresErrorCodes.ForeignKeyViolation, ContentSourceCategoryEntityConfiguration.ContentSourceConstraint)
                => ContentSourceCategoryErrors.RangeSourceNotStored(),
            _ => null,
        };
    }
}
