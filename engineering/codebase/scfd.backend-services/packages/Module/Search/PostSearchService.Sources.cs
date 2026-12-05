using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed partial class PostSearchService
{
    /// <inheritdoc />
    public async Task<Result<PostSearchSources>> GetAllSources(CancellationToken cancellationToken)
    {
        var sourcesResult = await registry.ListSourcesAsync(cancellationToken);

        if (sourcesResult is Result<IReadOnlyList<SourceModel>>.Failure sourceFailure)
            return Result<PostSearchSources>.Fail(sourceFailure.Error);

        var sources = ((Result<IReadOnlyList<SourceModel>>.Success)sourcesResult).Value
            .Where(source => source.TurnedOn && source.State != SourceState.Retired && source.Permission != SourcePermission.Denied)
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
