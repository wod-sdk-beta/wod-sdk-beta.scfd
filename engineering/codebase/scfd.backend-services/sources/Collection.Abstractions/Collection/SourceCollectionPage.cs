using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents one catalog page: the ads it lists and the cursor of the next page.</summary>
/// <param name="RequestUrl">The page that was read.</param>
/// <param name="Items">The ads the page lists, on the registry's host.</param>
/// <param name="Next">The cursor of the next page or route; <see langword="null"/> when the walk is done.</param>
/// <param name="IsComplete">Whether the walk is done: no page and no route follows.</param>
/// <param name="ResourceUsage">What the read spent.</param>
public sealed record SourceCollectionPage(
    Uri RequestUrl,
    IReadOnlyList<DiscoveredUrl> Items,
    string? Next,
    bool IsComplete,
    FetchResourceUsage ResourceUsage);
