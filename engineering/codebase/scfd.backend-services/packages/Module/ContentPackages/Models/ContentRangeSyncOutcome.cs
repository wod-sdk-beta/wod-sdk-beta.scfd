namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

/// <summary>Represents what one vector's range stored: each input's id and the changes.</summary>
internal sealed record ContentRangeSyncOutcome
{
    /// <summary>Gets the stored id of every input, in input order, unchanged ones included.</summary>
    public IReadOnlyList<Guid> StoredIds { get; init; } = [];

    /// <summary>Gets the ids of the rows the range inserted, in input order.</summary>
    public IReadOnlyList<Guid> InsertedIds { get; init; } = [];

    /// <summary>Gets the number of stored rows whose values changed.</summary>
    public int Updated { get; init; }
}
