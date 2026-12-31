using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Reads processor evidence through the owning post.</summary>
internal sealed class ModulePostProcessingBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IValidator<PostProcessingPage> pageValidator) : IPostProcessingBroker
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostProcessingModel>>> GetAllAsync(
        Guid postId,
        int limit = 50,
        Guid? contentSourceId = null,
        CancellationToken cancellationToken = default)
    {
        // The post is looked for before the page is judged, so the read takes a limit the store accepts.
        var results = await PostgresPostProcessingReadRepository.ReadSnapshotAsync(database, postId,
            Math.Clamp(limit, 1, PostProcessingPage.MaxLimit), contentSourceId, cancellationToken);

        if (results is null)
            return Result<IReadOnlyList<PostProcessingModel>>.Fail(PostErrors.NotFound());
        if (pageValidator.Check(new PostProcessingPage(limit)) is { } invalid)
            return Result<IReadOnlyList<PostProcessingModel>>.Fail(invalid);

        return Result<IReadOnlyList<PostProcessingModel>>.Ok(results);
    }
}
