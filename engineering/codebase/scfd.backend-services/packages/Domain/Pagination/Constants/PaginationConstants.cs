namespace WoD.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;

/// <summary>Holds the defaults and limits for SCFD pagination.</summary>
public static class PaginationConstants
{
    /// <summary>Holds the number of results per page when a new request omits the size.</summary>
    public const int DefaultPageSize = 5;

    /// <summary>Holds the most results allowed per page.</summary>
    public const int MaxPageSize = 500;
}
