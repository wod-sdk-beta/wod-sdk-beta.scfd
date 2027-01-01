using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Repositories;

/// <summary>Creates the errors of a range upsert its readback did not confirm.</summary>
internal static class UpsertRangeErrors
{
    /// <summary>Creates the error for a stored row that is missing or differs from its input after the write.</summary>
    /// <param name="entityType">The name of the row's entity type.</param>
    /// <param name="key">The input's unique key.</param>
    /// <returns>The error.</returns>
    public static AppError StoredRowDiffers(string entityType, object key)
    {
        return AppErrorFactory.Conflict(
            $"The stored {entityType} '{key}' does not match the submitted row after the write.");
    }

    /// <summary>Creates the error for a write whose returned rows do not pair with the submitted range.</summary>
    /// <param name="entityType">The name of the rows' entity type.</param>
    /// <returns>The error.</returns>
    public static AppError UnexpectedRows(string entityType)
    {
        return AppErrorFactory.DataIntegrity(
            $"The {entityType} range write returned rows that do not pair with its input.");
    }
}
