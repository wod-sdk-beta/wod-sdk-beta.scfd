using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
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

        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        // One snapshot shows the post, its links and their results as of the same moment. The read takes no container
        // lock and no row lock, so it neither waits for the container's writes nor holds them up.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await connection.ExecuteAsync(transaction, "SET TRANSACTION READ ONLY", cancellationToken);

        if (!await PostgresPostProcessingReadRepository.IsPostPresentAsync(connection, transaction, postId, cancellationToken))
            return Result<IReadOnlyList<PostProcessingModel>>.Fail(AppErrorFactory.NotFound("The post was not found."));

        var results = await PostgresPostProcessingReadRepository.ReadAsync(connection, transaction, postId, limit, postSourceId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Result<IReadOnlyList<PostProcessingModel>>.Ok(results);
    }
}
