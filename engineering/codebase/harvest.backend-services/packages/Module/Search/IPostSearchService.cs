using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

/// <summary>Searches one already-authorized container. A service host resolves container access before calling this service.</summary>
internal interface IPostSearchService
{
    /// <summary>Starts a ranked search. A null tenant denotes the operator.</summary>
    Task<Result<PostSearchResult>> StartSearchAsync(
        PostSearchStartQuery query, Guid? tenantId, bool embeddingsEnabled, CancellationToken cancellationToken);

    /// <summary>Reads a page from a search in its original caller scope.</summary>
    Task<Result<PostSearchResult>> ReadSavedPageAsync(PostSearchReadSavedPageQuery query, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>Lists sources in an authorized container. A shared-only caller sees the tenant-visible portion of the pool.</summary>
    Task<Result<PostSearchSources>> GetAllSources(ContainerModel container, bool sharedOnly, CancellationToken cancellationToken);

    /// <summary>Indexes one operator-requested batch in a container whose embeddings are enabled.</summary>
    Task<Result<PostSearchIndexed>> IndexAsync(Guid containerId, int limit, bool listingsOnly, CancellationToken cancellationToken);
}

/// <summary>Reports how many pending documents this batch considered and how many still matched when written.</summary>
public sealed record PostSearchIndexed(int Considered, int Indexed);
