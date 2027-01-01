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
internal readonly record struct SelectorOutcome(
    Guid PostId,
    DeliveryEventType Type,
    string Reason);

/// <summary>Judges stored posts against one selector and writes what the subscription receives, in chunks.</summary>
/// <param name="connection">The connection the reads and writes run on.</param>
/// <param name="listingMaps">The maps a post's listing fields are read by.</param>
/// <param name="selector">The selector, normalized.</param>
/// <param name="schema">The subscription's schema, or null.</param>
/// <param name="context">The subscription's own context.</param>
/// <param name="isPreparing">Whether every match is prepared as the backfill of a new subscription.</param>
/// <remarks>Judge before the posts lock and again under it: only a post that moved meanwhile is judged twice.</remarks>
internal sealed class SelectorJudge(
    NpgsqlConnection connection,
    ListingFieldMaps listingMaps,
    SubscriptionSelector selector,
    string? schema,
    IReadOnlyDictionary<string, string> context,
    bool isPreparing)
{
    private readonly Dictionary<Guid, (int Revision, int Found, SelectorEvaluation Evaluation)> _judged = [];
    private readonly Guid[] _pipelines = [.. PostgresSelectorRepository.ToPipelineIds(selector).Distinct()];

    /// <summary>Judges every candidate without a verdict on its current revision and finders.</summary>
    internal async Task JudgeAsync(
        NpgsqlTransaction? transaction,
        IReadOnlyList<SelectorCandidate> candidates,
        CancellationToken ct)
    {
        var publishers = await PostgresSelectorRepository.ReadContentPublishersAsync(connection, transaction, ct);
        // A pipeline that finds a stored post raises no revision, so the finders are compared too.
        var found = _pipelines.Length == 0 || _judged.Count == 0 ? new Dictionary<Guid, int>()
            : await PostgresLinkPipelineRepository.CountFoundAsync(connection, transaction, [.. candidates.Select(candidate => candidate.PostId)], _pipelines, ct);
        var unjudged = candidates.Where(candidate => !_judged.TryGetValue(candidate.PostId, out var known) || known.Revision != candidate.Revision
            || known.Found != found.GetValueOrDefault(candidate.PostId)).Select(candidate => candidate.PostId).ToList();
        foreach (var chunk in unjudged.Chunk(DeliveryEventWriter.BackfillChunkSize))
        {
            var posts = await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, chunk, ct);
            var sections = await PostgresSelectorRepository.ReadSectionsAsync(connection, transaction, [selector], posts.SelectMany(post => post.Links).Select(link => link.Id), ct);
            foreach (var post in posts)
                _judged[post.Id] = (post.Revision, sections.Values.Sum(section => post.Links.Count(link => section.LinkIds.Contains(link.Id))),
                    SubscriptionSelectorMatcher.Evaluate(selector, PostgresSelectorRepository.ToSelectorFacts(post, publishers), sections, schema, context));
            if (isPreparing)
                await PostgresBackfillRepository.SetRangeAsync(connection, transaction, [.. posts.Where(post => Find(post.Id) == SelectorVerdictType.Match)
                    .Select(post => new DeliveryBackfillEvent(post, DeliveryEventType.PostNew, "backfill", PostgresSelectorRepository.ToMatchedJson(1, _judged[post.Id].Evaluation), null))], ct);
        }
    }

    /// <summary>Returns the verdict on a post, or null when it was never judged.</summary>
    internal SelectorVerdictType? Find(Guid postId)
    {
        return _judged.TryGetValue(postId, out var known) ? known.Evaluation.VerdictType : null;
    }

    /// <summary>Writes the outcomes under the selector's version and returns the events written of each type.</summary>
    /// <param name="transaction">The transaction that holds the posts lock.</param>
    /// <param name="subscriptionId">The subscription whose log takes the events.</param>
    /// <param name="version">The version of the selector that judged the posts.</param>
    /// <param name="outcomes">The events to write, in the order they enter the log.</param>
    /// <param name="at">The time the events are stamped with.</param>
    /// <param name="ct">Cancels the write.</param>
    internal async Task<IReadOnlyDictionary<DeliveryEventType, int>> AppendRangeAsync(
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        int version,
        IReadOnlyList<SelectorOutcome> outcomes,
        DateTimeOffset at,
        CancellationToken ct)
    {
        var written = new Dictionary<DeliveryEventType, int>();
        foreach (var chunk in outcomes.Chunk(DeliveryEventWriter.BackfillChunkSize))
        {
            var byPost = chunk.ToDictionary(outcome => outcome.PostId);
            var posts = await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, [.. chunk.Select(outcome => outcome.PostId)], ct);
            var events = posts.Select(post => new DeliveryBackfillEvent(post, byPost[post.Id].Type, byPost[post.Id].Reason,
                PostgresSelectorRepository.ToMatchedJson(version, _judged[post.Id].Evaluation),
                $":s{version}")).ToList();
            foreach (var (type, count) in await PostgresSubscriptionRepository.AppendEventRangeAsync(connection, transaction, subscriptionId, events, at, ct))
                written[type] = written.GetValueOrDefault(type) + count;
        }

        return written;
    }
}
