using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Reads;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

/// <summary>Integrates the SCFD read contract over the local store with operator access.</summary>
internal sealed class ModuleScfdReadBroker(IPostSearchService search, IPostBroker posts, IRegistrationBroker registry) : IScfdReadBroker
{
    /// <inheritdoc />
    public async Task<Result<PostSearchSources>> GetAllSources(Guid containerId, CancellationToken cancellationToken = default)
    {
        if (await GetActiveContainerAsync(containerId, cancellationToken) is not { } container)
            return Result<PostSearchSources>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        return await search.GetAllSources(container, sharedOnly: false, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostById(Guid containerId, Guid postId, CancellationToken cancellationToken = default) =>
        posts.GetPostAsync(containerId, postId, cancellationToken);

    private async Task<ContainerModel?> GetActiveContainerAsync(Guid containerId, CancellationToken cancellationToken) =>
        await registry.GetContainerAsync(containerId, cancellationToken)
            is Result<ContainerModel>.Success { Value: { State: ContainerState.Active } container } ? container : null;
}
