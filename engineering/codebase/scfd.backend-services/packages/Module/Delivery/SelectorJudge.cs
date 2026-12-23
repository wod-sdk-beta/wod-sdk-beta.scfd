using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents an event a selector subscription receives for a judged post.</summary>
/// <param name="PostId">The post.</param>
/// <param name="Type">The event's type.</param>
/// <param name="Reason">Why it is written: <c>backfill</c> or <c>resync</c>.</param>
internal readonly record struct SelectorOutcome(Guid PostId, DeliveryEventType Type, string Reason);

/// <summary>Judges stored posts against one selector and writes what the subscription receives, in chunks.</summary>
/// <remarks>Judge before the posts lock and again under it: only a post with a newer revision is read twice.</remarks>
internal sealed class SelectorJudge(NpgsqlConnection connection, ListingFieldMaps listingMaps, SubscriptionSelector selector, string? schema,
    IReadOnlyDictionary<string, string> context)
{
    private readonly Dictionary<Guid, (int Revision, SelectorEvaluation Evaluation)> judged = [];
    private SelectorScope? scope;

    /// <summary>Judges every candidate whose current revision has no verdict yet.</summary>
    internal async Task JudgeAsync(NpgsqlTransaction? transaction, IEnumerable<SelectorCandidate> candidates, CancellationToken ct)
    {
        scope ??= await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, [selector], ct);
        var unjudged = candidates.Where(candidate => !judged.TryGetValue(candidate.PostId, out var known) || known.Revision != candidate.Revision)
            .Select(candidate => candidate.PostId).ToList();
        foreach (var chunk in unjudged.Chunk(DeliveryEventWriter.BackfillChunkSize))
            foreach (var post in await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, chunk, ct))
                judged[post.Id] = (post.Revision, SubscriptionSelectorMatcher.Evaluate(
                    selector, PostgresSelectorRepository.Facts(post, scope.ContentPublishers), scope.Sections, schema, context));
    }

    /// <summary>Returns the verdict on a post, or null when it was never judged.</summary>
    internal SelectorVerdictType? Find(Guid postId) => judged.TryGetValue(postId, out var known) ? known.Evaluation.VerdictType : null;

    /// <summary>Writes the outcomes under the selector's version and returns the events written of each type.</summary>
    internal async Task<IReadOnlyDictionary<DeliveryEventType, int>> AppendRangeAsync(NpgsqlTransaction transaction, Guid subscriptionId, int version,
        IReadOnlyList<SelectorOutcome> outcomes, DateTimeOffset at, CancellationToken ct)
    {
        var written = new Dictionary<DeliveryEventType, int>();
        foreach (var chunk in outcomes.Chunk(DeliveryEventWriter.BackfillChunkSize))
        {
            var byPost = chunk.ToDictionary(outcome => outcome.PostId);
            var posts = await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, [.. chunk.Select(outcome => outcome.PostId)], ct);
            var events = posts.Select(post => new DeliveryBackfillEvent(post, byPost[post.Id].Type, byPost[post.Id].Reason,
                PostgresSelectorRepository.Matched(version, judged[post.Id].Evaluation), $":s{version}")).ToList();
            foreach (var (type, count) in await DeliveryEventWriter.AppendRangeAsync(connection, transaction, subscriptionId, events, at, ct))
                written[type] = written.GetValueOrDefault(type) + count;
        }

        return written;
    }
}
