using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Searches the one shared pool. A service host resolves the caller's route scopes before calling this service.</summary>
internal interface IPostSearchService
{
    /// <summary>Starts a ranked search. A null tenant denotes the operator.</summary>
    Task<Result<PostSearchResult>> StartSearchAsync(
        PostSearchStartQuery query, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>Reads a page from a search in its original tenant link.</summary>
    Task<Result<PostSearchResult>> ReadSavedPageAsync(PostSearchReadSavedPageQuery query, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>Lists every source of the pool that is on, not retired and not denied.</summary>
    Task<Result<PostSearchSources>> GetAllPostSources(CancellationToken cancellationToken);
}
