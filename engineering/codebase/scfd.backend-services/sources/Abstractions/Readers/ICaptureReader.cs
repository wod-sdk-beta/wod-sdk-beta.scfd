using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

/// <summary>Reads one format of fetched document — RSS, ICS, JSON-LD, a sitemap, a link card — into captures.</summary>
/// <remarks>Generic family readers stay public in SCFD; named-source brokers compose them. A reader only parses; a
/// broker does I/O only through <c>IPageFetcher</c>, <c>IFetchHostGate</c> or a collector, never through its own
/// HttpClient.</remarks>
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
    /// <returns>The captures and addresses; <c>SerializationFailed</c> when the document is not the reader's format.</returns>
    Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default);

    /// <summary>Names the fields the capture's source always has that this capture misses. A reader names none unless its
    /// source never publishes an item without them; the engine and the collectors fail a parse that misses one.</summary>
    /// <param name="capture">A capture this reader read.</param>
    /// <returns>The missing field names; empty when the capture misses none.</returns>
    IReadOnlyList<string> MissingFields(Capture capture) => [];
}
