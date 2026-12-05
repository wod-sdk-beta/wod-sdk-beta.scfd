using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed partial class PostSearchService
{
    /// <inheritdoc />
    public async Task<Result<PostSearchSources>> GetAllPostSources(CancellationToken cancellationToken)
    {
        var postSourcesResult = await registry.ListPostSourcesAsync(cancellationToken);

        if (postSourcesResult is Result<IReadOnlyList<PostSourceModel>>.Failure postSourceFailure)
            return Result<PostSearchSources>.Fail(postSourceFailure.Error);

        var sources = ((Result<IReadOnlyList<PostSourceModel>>.Success)postSourcesResult).Value
            .Where(source => source.TurnedOn && source.State != PostSourceState.Retired && source.Permission != PostSourcePermission.Denied)
            .Select(source => new PostSearchSource(source.Id, source.PostPublisherId, source.Name ?? source.Handle, source.Handle, source.Family,
                source.State, source.ModelProcessing))
            .ToArray();
        var visiblePublisherIds = sources.Select(source => source.PostPublisherId).OfType<Guid>().ToHashSet();

        if (visiblePublisherIds.Count == 0)
            return Result<PostSearchSources>.Ok(new(sources, []));

        var publishers = await registry.ListPostPublishersAsync(cancellationToken);

        return publishers.Match(
            value => Result<PostSearchSources>.Ok(new(sources, [.. value.Where(publisher => visiblePublisherIds.Contains(publisher.Id))
                .Select(publisher => new PostSearchPublisher(publisher.Id, publisher.Name))])),
            Result<PostSearchSources>.Fail);
    }
}
