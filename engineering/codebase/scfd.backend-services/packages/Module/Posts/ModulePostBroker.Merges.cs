using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    /// <inheritdoc />
    public async Task<Result<PostMergeModel>> MergeAsync(
        Guid survivorId,
        Guid loserId,
        CancellationToken cancellationToken = default)
    {
        if (mergeValidator.Check(new MergePostsRequest { SurvivorId = survivorId, LoserId = loserId }) is { } invalid)
            return Result<PostMergeModel>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);
        var survivor = await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, survivorId, cancellationToken);
        var loser = await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, loserId, cancellationToken);

        if (survivor is null || loser is null) return Result<PostMergeModel>.Fail(PostErrors.MergePostsNotFound());
        if (survivor.MergedInto is not null || loser.MergedInto is not null)
            return Result<PostMergeModel>.Fail(PostErrors.MergePostMerged());
        if (await PostgresPostDuplicateRepository.HasOpenMergeAsync(connection, transaction, [survivorId, loserId], cancellationToken))
            return Result<PostMergeModel>.Fail(PostErrors.MergeOpen());

        var now = clock.UtcNow;
        var mergeId = Guid.CreateVersion7(now);
        var loserBefore = await PostgresPostRepository.ReadBaseAndRevisionAsync(connection, transaction, loserId, cancellationToken);
        await PostgresPostDuplicateRepository.MergeAsync(connection, transaction, mergeId, survivorId, loserId, now, cancellationToken);
        await PostgresPostRepository.RecordRevisionAsync(connection, transaction, loserId, loserBefore, now, cancellationToken);
        var before = await ResolveAsync(connection, transaction, survivorId, now, true, cancellationToken);
        var merged = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, loserId, cancellationToken))!;
        var resolved = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, survivorId, cancellationToken))!;
        await DeliveryEventWriter.AppendAsync(connection, transaction, merged, loser.Status, DeliveryEventType.PostMerged, null, null, now, _postFilters, [], cancellationToken);
        await DeliveryEventWriter.AppendAsync(connection, transaction, resolved, before, DeliveryEventType.PostChanged, null, null, now, _postFilters, [], cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<PostMergeModel>.Ok(new PostMergeModel { Id = mergeId, SurvivorId = survivorId, LoserId = loserId, IsUndone = false });
    }

    /// <inheritdoc />
    public async Task<Result<PostMergeModel>> UnmergeAsync(Guid mergeId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);
        var merge = await PostgresPostDuplicateRepository.ReadMergeAsync(connection, transaction, mergeId, cancellationToken);

        if (merge is null) return Result<PostMergeModel>.Fail(PostErrors.MergeNotFound());

        var (survivorId, loserId, links, undone) = (merge.SurvivorId, merge.LoserId, merge.LinkIds, merge.IsUndone);

        if (undone)
        {
            await transaction.CommitAsync(cancellationToken);

            return Result<PostMergeModel>.Ok(new PostMergeModel { Id = mergeId, SurvivorId = survivorId, LoserId = loserId, IsUndone = true });
        }

        var now = clock.UtcNow;
        var merged = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, survivorId, cancellationToken))!;
        await PostgresPostDuplicateRepository.UnmergeAsync(connection, transaction, mergeId, survivorId, loserId, links, now, cancellationToken);
        await ResolveAsync(connection, transaction, survivorId, now, true, cancellationToken);
        await ResolveAsync(connection, transaction, loserId, now, true, cancellationToken);
        var survivor = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, survivorId, cancellationToken))!;
        var loser = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, loserId, cancellationToken))!;
        await DeliveryEventWriter.AppendAsync(connection, transaction, survivor, merged.Status, DeliveryEventType.PostUnmerged, null, null, now, _postFilters, [], cancellationToken);
        // A merged post was out of sight, so it returns as a gone one does.
        await DeliveryEventWriter.AppendAsync(connection, transaction, loser, PostStatus.Gone, DeliveryEventType.PostUnmerged, null, null, now, _postFilters, [], cancellationToken);
        // The survivor lost links, and nobody judged the merged post while it was away.
        await DeliveryEventWriter.AppendVerdictsAsync(connection, transaction, survivor, merged, null, null, now, _postFilters, cancellationToken);
        await DeliveryEventWriter.AppendVerdictsAsync(connection, transaction, loser, null, null, null, now, _postFilters, cancellationToken);
        if (extraction.IsResolvingSubjects)
            foreach (var post in new[] { survivor, loser })
                await PostgresSubjectRepository.QueueAsync(connection, transaction, post.Id, PostTagsContent.Hash(post.Base), now, null, force: true, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<PostMergeModel>.Ok(new PostMergeModel { Id = mergeId, SurvivorId = survivorId, LoserId = loserId, IsUndone = true });
    }
}
