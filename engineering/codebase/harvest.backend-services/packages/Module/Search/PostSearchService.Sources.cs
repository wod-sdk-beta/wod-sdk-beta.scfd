using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal sealed partial class PostSearchService
{
    /// <inheritdoc />
    public async Task<Result<PostSearchSources>> GetAllSources(ContainerModel container, bool sharedOnly, CancellationToken cancellationToken)
    {
        var sourcesResult = await registry.ListSourcesAsync(container.Id, cancellationToken);

        if (sourcesResult is Result<IReadOnlyList<SourceModel>>.Failure sourceFailure)
            return Result<PostSearchSources>.Fail(sourceFailure.Error);

        bool requireShareable = sharedOnly && container.Kind == ContainerKind.Pool;
        var sources = ((Result<IReadOnlyList<SourceModel>>.Success)sourcesResult).Value
            .Where(source => source.TurnedOn && source.State != SourceState.Retired && source.Permission != SourcePermission.Denied
                && (!requireShareable || source.PoolShareable))
            .Select(source => new PostSearchSource(source.Id, source.GroupId, source.Name ?? source.Handle, source.Handle, source.Family,
                source.State, source.ModelProcessing))
            .ToArray();
        var visibleGroupIds = sources.Select(source => source.GroupId).OfType<Guid>().ToHashSet();

        if (visibleGroupIds.Count == 0)
            return Result<PostSearchSources>.Ok(new(sources, []));

        var groups = await registry.ListSourceGroupsAsync(container.Id, cancellationToken);

        return groups.Match(
            value => Result<PostSearchSources>.Ok(new(sources, [.. value.Where(group => visibleGroupIds.Contains(group.Id))
                .Select(group => new PostSearchSourceGroup(group.Id, group.Name))])),
            Result<PostSearchSources>.Fail);
    }
}
