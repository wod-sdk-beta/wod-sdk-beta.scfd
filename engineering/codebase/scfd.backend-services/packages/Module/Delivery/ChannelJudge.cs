using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Judges the stored posts a pipeline found by a channel declaration and prepares the passing ones.</summary>
/// <remarks>Judge before the posts lock and again under it: only a post that moved meanwhile is judged twice.</remarks>
internal sealed class ChannelJudge(
    NpgsqlConnection connection,
    ListingFieldMaps listingMaps,
    DeliveryPostFilters filters,
    SubscriptionDeclaration declaration)
{
    private readonly Dictionary<Guid, (int Revision, bool IsPassing)> _judged = [];
    private (string? Url, bool IsRestrictedToPath) _judgedSection;

    /// <summary>Judges every candidate without a verdict on its current revision and returns the passing ones, by id.</summary>
    internal async Task<IReadOnlyList<Guid>> JudgeAsync(NpgsqlTransaction? transaction, CancellationToken ct)
    {
        var pipelineId = declaration.PipelineId!.Value;

        if (await PostgresSubscriptionRepository.ReadPipelineSectionAsync(connection, transaction, pipelineId, ct) is not { } section) return [];

        // The pipeline's section may be edited while the caller waits for the lock.
        if (_judgedSection != (section.Scope.Url, section.Scope.IsRestrictedToPath)) _judged.Clear();

        _judgedSection = (section.Scope.Url, section.Scope.IsRestrictedToPath);
        var candidates = await PostgresSubscriptionRepository.ReadChannelCandidatesAsync(connection, transaction, pipelineId, declaration.BackfillSinceUtc, ct);
        var unjudged = candidates.Where(candidate => !_judged.TryGetValue(candidate.PostId, out var known) || known.Revision != candidate.Revision)
            .Select(candidate => candidate.PostId).ToList();
        foreach (var chunk in unjudged.Chunk(DeliveryEventWriter.BackfillChunkSize))
        {
            var posts = await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, chunk, ct);
            foreach (var post in posts)
                _judged[post.Id] = (post.Revision, DeliveryEventWriter.IsWithinSection(section.ContentSourceId, section.Scope, post)
                    && filters.IsMatch(declaration.FilterKey, post.Base));
            await PostgresBackfillRepository.SetRangeAsync(connection, transaction, [.. posts.Where(post => _judged[post.Id].IsPassing)
                .Select(post => new DeliveryBackfillEvent(post, DeliveryEventType.PostNew, "backfill", null, null))], ct);
        }

        return [.. candidates.Select(candidate => candidate.PostId).Where(postId => _judged.TryGetValue(postId, out var known) && known.IsPassing)];
    }
}
