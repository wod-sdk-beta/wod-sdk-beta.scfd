using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

/// <summary>Reads one format of fetched document — RSS, ICS, JSON-LD, a sitemap, a link card — into captures.</summary>
/// <remarks>A reader only parses; I/O goes through <c>IPageFetcher</c>, <c>IFetchHostGate</c> or a collector.</remarks>
public interface ICaptureReader
{
    /// <summary>Gets the reader's stable key, such as <c>rss</c> or <c>jsonld-event</c>.</summary>
    string Key { get; }

    /// <summary>Tells whether the reader understands the document.</summary>
    /// <param name="document">The fetched document.</param>
    /// <returns><c>true</c> when the reader can read it.</returns>
    bool CanRead(FetchedDocument document);

    /// <summary>Reads the document.</summary>
    /// <param name="document">The fetched document.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The captures and addresses; <c>SerializationFailed</c> when the format is not the reader's.</returns>
    Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default);

    /// <summary>Names the fields the capture's source always has that this capture misses.</summary>
    /// <param name="capture">A capture this reader read.</param>
    /// <returns>The missing field names; empty when the capture misses none.</returns>
    IReadOnlyList<string> MissingFields(Capture capture)
    {
        return [];
    }
}
