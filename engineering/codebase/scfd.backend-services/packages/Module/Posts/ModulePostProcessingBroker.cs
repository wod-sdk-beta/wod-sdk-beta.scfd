using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Reads processor evidence through the owning post and container.</summary>
internal sealed class ModulePostProcessingBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database) : IPostProcessingBroker
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostProcessingModel>>> ListAsync(Guid postId, int limit = 50,
        Guid? postSourceId = null, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
            return Result<IReadOnlyList<PostProcessingModel>>.Fail(AppErrorFactory.Validation("The result limit must be between 1 and 100."));

        var results = await PostgresPostProcessingReadRepository.ReadSnapshotAsync(database, postId, limit, postSourceId, cancellationToken);

        if (results is null)
            return Result<IReadOnlyList<PostProcessingModel>>.Fail(AppErrorFactory.NotFound("The post was not found."));

        return Result<IReadOnlyList<PostProcessingModel>>.Ok(results);
    }
}
