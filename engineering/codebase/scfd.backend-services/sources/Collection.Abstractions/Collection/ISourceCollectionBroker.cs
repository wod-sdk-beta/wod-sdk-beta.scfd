using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Reads one registry on demand: a catalog page or one ad, with no store and no SCFD type.</summary>
/// <remarks>Resolve a registry's broker by its <see cref="SourceKey"/>.</remarks>
public interface ISourceCollectionBroker
{
    /// <summary>Gets the registry's key, such as <c>olx_uz_website</c>; it is the broker's DI key.</summary>
    string SourceKey { get; }

    /// <summary>Gets how the broker reads a page: a static fetch or a browser render.</summary>
    SourceCollectionModeType ModeType { get; }

    /// <summary>Reads one catalog page.</summary>
    /// <remarks>Supply a category of this registry or a URL on its host.</remarks>
    /// <param name="request">The catalog request.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page's items and the next cursor, or a <see cref="SourceCollectionErrors"/> failure.</returns>
    Task<Result<SourceCollectionPage>> GetAllAsync(SourceGetAllRequest request, CancellationToken cancellationToken = default);

    /// <summary>Reads one ad by its registry id or its URL.</summary>
    /// <remarks>Supply an ad id this registry supports or a URL on its host.</remarks>
    /// <param name="request">The ad to read.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The ad's capture with its categories, or a <see cref="SourceCollectionErrors"/> failure.</returns>
    Task<Result<SourceCollectionItem>> GetByIdAsync(SourceGetByIdRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Reads one registry with that registry's own request.</summary>
/// <typeparam name="TRequest">The registry's catalog request; it picks the registry.</typeparam>
/// <remarks>A broker never saves: it returns what it read, and the caller stores it.</remarks>
public interface ISourceCollectionBroker<TRequest> : ISourceCollectionBroker
    where TRequest : SourceGetAllRequest
{
    /// <summary>Reads one catalog page using the registry's filters.</summary>
    /// <remarks>Supply a category of this registry or a URL on its host.</remarks>
    /// <param name="request">The catalog request, including the previous response's cursor when paging.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page's items and the next cursor, or a <see cref="SourceCollectionErrors"/> failure.</returns>
    Task<Result<SourceCollectionPage>> GetAllAsync(TRequest request, CancellationToken cancellationToken = default);
}
