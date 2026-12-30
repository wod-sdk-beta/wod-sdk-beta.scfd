namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Reads and writes the instance's record of which catalog entries are turned on.</summary>
/// <remarks>Call it after a successful setup; the record belongs to the instance, not a tenant.</remarks>
public interface IContentSourceCatalogRecords
{
    /// <summary>Lists the keys of the entries the instance turned off.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    Task<IReadOnlySet<string>> OffKeysAsync(CancellationToken cancellationToken = default);

    /// <summary>Links an entry's sources and turns the entry on; an entry already on keeps its record.</summary>
    /// <param name="entryKey">The entry's key.</param>
    /// <param name="contentSourceIds">The sources the setup created or found.</param>
    /// <param name="overrideOff">Whether an explicit request for this entry turns it on even when it was off.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    Task RecordSetUpAsync(
        string entryKey,
        IReadOnlyCollection<Guid> contentSourceIds,
        bool overrideOff,
        CancellationToken cancellationToken = default);
}
