using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Integrates the directory of available sources over the local registry.</summary>
internal sealed class ModuleContentSourceDirectoryBroker(IRegistrationBroker registry) : IContentSourceDirectoryBroker
{
    /// <inheritdoc />
    public async Task<Result<PostSearchSources>> GetAvailableContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        var contentSourcesResult = await registry.GetAllContentSourcesAsync(cancellationToken);

        if (contentSourcesResult is Result<IReadOnlyList<ContentSourceModel>>.Failure contentSourceFailure)
            return Result<PostSearchSources>.Fail(contentSourceFailure.Error);

        var sources = ((Result<IReadOnlyList<ContentSourceModel>>.Success)contentSourcesResult).Value
            .Where(source => source.IsTurnedOn && source.Status != ContentSourceStatus.Retired)
            .Select(source => new PostSearchSource(source.Id, source.ContentPublisherId, source.Name, source.Key, source.PlatformInstanceType, source.Status, source.ModelProcessingModeType))
            .ToArray();
        var visiblePublisherIds = sources.Select(source => source.ContentPublisherId).ToHashSet();

        if (visiblePublisherIds.Count == 0)
            return Result<PostSearchSources>.Ok(new(sources, []));

        var publishers = await registry.GetAllContentPublishersAsync(cancellationToken);

        return publishers.Match(
            value => Result<PostSearchSources>.Ok(new(sources, [.. value.Where(publisher => visiblePublisherIds.Contains(publisher.Id))
                .Select(publisher => new PostSearchPublisher(publisher.Id, publisher.Name))])),
            Result<PostSearchSources>.Fail);
    }
}
