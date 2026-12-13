using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents one ad: the neutral capture and what the read spent.</summary>
/// <param name="Capture">The ad as the registry's reader captured it.</param>
/// <param name="ResourceUsage">What the read spent.</param>
public record SourceCollectionItem(Capture Capture, FetchResourceUsage ResourceUsage);
