using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Reads one registry on demand: a catalog page or one ad, with no store and no SCFD type.</summary>
/// <remarks>A registry ships one broker per mode, keyed by its <see cref="SourceKey"/>; a product injects the key it needs,
/// SCFD and the pipeline runner resolve any registry by key. Every read obeys the registry's <c>robots.txt</c> and pace; a
/// challenge, block or rate limit is a failure, never solved.</remarks>
public interface ISourceCollectionBroker
{
    /// <summary>Gets the registry's key, such as <c>olx_uz_website</c>; it is the broker's DI key.</summary>
    string SourceKey { get; }

    /// <summary>Gets how the broker reads a page: a static fetch or a browser render.</summary>
    SourceCollectionModeType ModeType { get; }

    /// <summary>Reads one catalog page.</summary>
    /// <remarks>
    /// - Supply either a category belonging to this registry or a URL on its host.
    /// - Leave deals empty to read every deal the category offers.
    /// - For another page, pass the previous response's cursor with the same request.
    /// </remarks>
    /// <param name="request">The catalog request.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page's items and the cursor of the next page; a <see cref="SourceCollectionErrors"/> failure otherwise.</returns>
    Task<Result<SourceCollectionPage>> GetAllAsync(SourceGetAllRequest request, CancellationToken cancellationToken = default);

    /// <summary>Reads one ad by its registry id or its URL.</summary>
    /// <remarks>Supply either an ad ID supported by this registry or a URL on its host.</remarks>
    /// <param name="request">The ad to read.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The ad's capture with its categories; a <see cref="SourceCollectionErrors"/> failure otherwise.</returns>
    Task<Result<SourceCollectionItem>> GetByIdAsync(SourceGetByIdRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Reads one registry with that registry's own request: what a product injects for one registry, such as
/// <c>ISourceCollectionBroker&lt;OlxGetAllRequest&gt;</c>.</summary>
/// <typeparam name="TRequest">The registry's catalog request; it picks the registry.</typeparam>
/// <remarks>Only the implementation names the provider. A broker never saves: it returns what it read, and the caller
/// stores it. Registered, it is the same instance as the registry's keyed <see cref="ISourceCollectionBroker"/>.</remarks>
public interface ISourceCollectionBroker<TRequest> : ISourceCollectionBroker
    where TRequest : SourceGetAllRequest
{
    /// <summary>Reads one catalog page using the registry's filters.</summary>
    /// <remarks>Supply either a category belonging to this registry or a URL on its host.</remarks>
    /// <param name="request">The catalog request, including the previous response's cursor when paging.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page's items and the cursor of the next page; a <see cref="SourceCollectionErrors"/> failure otherwise.</returns>
    Task<Result<SourceCollectionPage>> GetAllAsync(TRequest request, CancellationToken cancellationToken = default);
}
