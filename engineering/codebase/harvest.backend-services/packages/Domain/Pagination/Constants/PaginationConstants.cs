namespace WoW.Two.Sdk.Beta.Be.Harvest.Domain.Pagination.Constants;

/// <summary>Holds the defaults and limits for SCFD pagination.</summary>
public static class PaginationConstants
{
    /// <summary>Holds the index of the first page.</summary>
    public const int FirstPageIndex = 0;

    /// <summary>Holds the number of results per page when a new request omits the size.</summary>
    public const int DefaultPageSize = 5;

    /// <summary>Holds the smallest page size SCFD accepts.</summary>
    public const int MinPageSize = 1;

    /// <summary>Holds the largest page size SCFD accepts.</summary>
    public const int MaxPageSize = 500;
}
