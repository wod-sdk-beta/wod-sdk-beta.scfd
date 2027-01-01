using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents a selector subscription with its verdict on a post.</summary>
/// <param name="Subscription">The subscription, with what its log holds of the post.</param>
/// <param name="Evaluation">The verdict on the post as it is.</param>
/// <param name="WasPassing">Whether the post before the write passed; false when no such post was given.</param>
internal sealed record JudgedSelector(
    SelectorSubscription Subscription,
    SelectorEvaluation Evaluation,
    bool WasPassing);

/// <summary>Appends a post revision to interested subscriptions inside the post writer's transaction.</summary>
/// <remarks>Described in <c>packages/Module/Delivery/delivery.md</c>.</remarks>
internal static class DeliveryEventWriter
{
    /// <summary>Appends a post write to the channel subscriptions that follow it, then to its selectors.</summary>
    /// <param name="connection">The connection the write runs on.</param>
    /// <param name="transaction">The post write's transaction.</param>
    /// <param name="post">The post after the write.</param>
    /// <param name="before">The post's status before the write.</param>
    /// <param name="type">The write's own type.</param>
    /// <param name="runId">The run that caused the write, or null.</param>
    /// <param name="linkId">The link that caused the write, or null.</param>
    /// <param name="at">The write's time.</param>
    /// <param name="filters">The host's post filters.</param>
    /// <param name="foundBy">The pipelines that found the post with this write.</param>
    /// <param name="ct">Cancels the write.</param>
    internal static async Task AppendAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        PostStatus? before,
        DeliveryEventType type,
        Guid? runId,
        Guid? linkId,
        DateTimeOffset at,
        DeliveryPostFilters filters,
        IReadOnlyCollection<Guid> foundBy,
        CancellationToken ct)
    {
        bool isReturning = ChannelDeliveryRules.IsReturning(before, StatusOf(post));
        var joined = new List<ChannelSubscription>();
        foreach (var subscription in await PostgresSubscriptionRepository.ReadChannelsAsync(connection, transaction, post.Id, null,
            type == DeliveryEventType.PostChanged, ct))
        {
            var verdict = Judge(subscription, post, filters);
            bool isStateUpdated = subscription.State != post.Status.ToString().ToLowerInvariant();

            if (verdict == true && !isStateUpdated && !subscription.IsUnmatched && subscription.Received is { } received
                && filters.ShouldIgnoreTagOnlyUpdate(subscription.FilterKey) && IsTagOnlyUpdate(received, post))
                continue;

            if (ChannelDeliveryRules.Choose(type, verdict, subscription.WasSeen, subscription.IsUnmatched, isStateUpdated, StatusOf(post),
                    isReturning || foundBy.Contains(subscription.PipelineId)) is not { } delivered)
                continue;

            await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, subscription.Id, post, delivered, runId, linkId, "ingest", at,
                null, null, ct);
            if (!subscription.WasSeen && type != DeliveryEventType.PostNew)
                joined.Add(subscription);
        }
        await AppendStoredAnswerAsync(connection, transaction, post, joined, at, filters, ct);

        string state = post.Status.ToString().ToLowerInvariant();
        foreach (var (selector, evaluation, _) in await JudgeSelectorsAsync(connection, transaction, post, null, null, ct))
            if (SubscriptionSelectorMatcher.Choose(type, evaluation.VerdictType, selector.WasSeen, selector.IsUnmatched, selector.State != state, StatusOf(post), isReturning) is { } delivered)
                await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, selector.Id, post, delivered, runId, linkId, "ingest", at,
                    PostgresSelectorRepository.ToMatchedJson(selector.Version, evaluation), null, ct);
    }

    /// <summary>Judges a post once more, as a content change, after a lifecycle write that changed its content.</summary>
    /// <param name="connection">The connection the write runs on.</param>
    /// <param name="transaction">The post write's transaction.</param>
    /// <param name="post">The post after the write.</param>
    /// <param name="before">The post before the write, or null when an unmerge gives it back.</param>
    /// <param name="runId">The run that caused the write, or null.</param>
    /// <param name="linkId">The link that caused the write, or null.</param>
    /// <param name="at">The write's time.</param>
    /// <param name="filters">The host's post filters.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <remarks>Call it after the write's own event; a verdict the subscription already knows writes nothing.</remarks>
    internal static async Task AppendVerdictsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        PostModel? before,
        Guid? runId,
        Guid? linkId,
        DateTimeOffset at,
        DeliveryPostFilters filters,
        CancellationToken ct)
    {
        if (before is not null && ChannelDeliveryRules.HasSameContent(before, post, JsonOptionsConstants.Default)) return;

        bool isReturning = ChannelDeliveryRules.IsReturning(before?.Status ?? PostStatus.Gone, StatusOf(post));
        var joined = new List<ChannelSubscription>();
        foreach (var subscription in await PostgresSubscriptionRepository.ReadChannelsAsync(connection, transaction, post.Id, null, false, ct))
        {
            var verdict = Judge(subscription, post, filters);

            if (!ChannelDeliveryRules.IsVerdictNew(verdict, subscription.WasSeen, subscription.IsUnmatched, before is not null && Judge(subscription, before, filters) == true)
                || ChannelDeliveryRules.Choose(DeliveryEventType.PostChanged, verdict, subscription.WasSeen, subscription.IsUnmatched, isStateUpdated: false,
                    StatusOf(post), isReturning) is not { } delivered)
                continue;

            await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, subscription.Id, post, delivered, runId, linkId, "ingest", at,
                null, null, ct);
            if (!subscription.WasSeen) joined.Add(subscription);
        }
        await AppendStoredAnswerAsync(connection, transaction, post, joined, at, filters, ct);
        await AppendSelectorVerdictsAsync(connection, transaction, post, before, null, runId, linkId, at, null, ct);
    }

    /// <summary>Appends an unchanged post to the subscriptions of the pipelines that found it only now.</summary>
    /// <remarks>A gone post sends nothing; it reaches them when it comes back.</remarks>
    internal static async Task AppendFoundAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        IReadOnlyCollection<Guid> foundBy,
        Guid? runId,
        Guid? linkId,
        DateTimeOffset at,
        DeliveryPostFilters filters,
        CancellationToken ct)
    {
        if (foundBy.Count == 0 || post.MergedInto is not null || post.Status is not (PostStatus.Live or PostStatus.Suspect)) return;

        var joined = new List<ChannelSubscription>();
        foreach (var subscription in await PostgresSubscriptionRepository.ReadChannelsAsync(connection, transaction, post.Id, foundBy, false, ct))
            if (!subscription.WasSeen && Judge(subscription, post, filters) == true)
            {
                await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, subscription.Id, post, DeliveryEventType.PostNew, runId,
                    linkId, "ingest", at, null, null, ct);
                joined.Add(subscription);
            }
        await AppendStoredAnswerAsync(connection, transaction, post, joined, at, filters, ct);
        // A find raises no revision, so it names itself: a verdict may turn more than once at one revision.
        await AppendSelectorVerdictsAsync(connection, transaction, post, null, foundBy, runId, linkId, at, $":f{linkId:N}:{foundBy.First():N}", ct);
    }

    /// <summary>Judges a post by a channel's section and filter; null when the filter is absent or threw.</summary>
    private static bool? Judge(
        ChannelSubscription subscription,
        PostModel post,
        DeliveryPostFilters filters)
    {
        return IsWithinSection(subscription.ContentSourceId, subscription.Scope, post) ? filters.IsPassing(subscription.FilterKey, post.Base) : false;
    }

    /// <summary>Tells whether one of the post's live links lies in a pipeline's section of its source.</summary>
    internal static bool IsWithinSection(
        Guid contentSourceId,
        PipelineScope scope,
        PostModel post)
    {
        return !scope.IsRestrictedToPath
            || post.Links.Any(link => link.ContentSourceId == contentSourceId && scope.HasUrl(link.Url));
    }

    private static bool IsTagOnlyUpdate(string received, PostModel post)
    {
        return ChannelDeliveryRules.IsTagOnlyUpdate(JsonNode.Parse(received), JsonNode.Parse(StoreJson.Write(post)));
    }

    /// <summary>Returns the post's status, or null when it is merged into another post.</summary>
    private static PostStatus? StatusOf(PostModel post)
    {
        return post.MergedInto is null ? post.Status : null;
    }

    /// <summary>Appends a done extraction answer to the holders of the post as <c>post.extracted</c>.</summary>
    /// <remarks>A selector whose log lacks the post as it is gets it first, as an event without the answer.</remarks>
    internal static async Task AppendExtractedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        string extrasKey,
        JsonElement extras,
        string itemSuffix,
        DateTimeOffset at,
        DeliveryPostFilters filters,
        CancellationToken ct)
    {
        var carrying = WithExtras(post, extrasKey, extras);
        foreach (var holder in await PostgresSubscriptionRepository.ReadPostHoldersAsync(connection, transaction, post.Id, ct))
            if (IsWithinSection(holder.ContentSourceId, holder.Scope, carrying) && filters.IsPassing(holder.FilterKey, carrying.Base) == true)
                await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, holder.Id, carrying, DeliveryEventType.PostExtracted,
                    null, null, "ingest", at, null, itemSuffix, ct);

        string state = post.Status.ToString().ToLowerInvariant();
        foreach (var (selector, evaluation, _) in await JudgeSelectorsAsync(connection, transaction, post, null, null, ct))
        {
            if (SubscriptionSelectorMatcher.Choose(DeliveryEventType.PostExtracted, evaluation.VerdictType, selector.WasSeen, selector.IsUnmatched, selector.State != state,
                    StatusOf(post), isReturning: false) is not { } delivered)
                continue;

            string matched = PostgresSelectorRepository.ToMatchedJson(selector.Version, evaluation);
            var missing = delivered != DeliveryEventType.PostExtracted ? delivered : selector.IsUnmatched ? DeliveryEventType.PostChanged : (DeliveryEventType?)null;
            // An item of its own: a write, or the same answer sent before, may have sent this type at this revision.
            if (missing is { } plain)
                await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, selector.Id, post, plain, null, null, "ingest", at, matched,
                    plain == DeliveryEventType.PostNew ? null : $"{itemSuffix}:t{at.UtcTicks}", ct);
            if (missing != DeliveryEventType.PostUnmatched)
                await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, selector.Id, carrying, DeliveryEventType.PostExtracted,
                    null, null, "ingest", at, matched, itemSuffix, ct);
        }
    }

    /// <summary>Appends the post's stored listing answer to subscriptions that got the post only now.</summary>
    private static async Task AppendStoredAnswerAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        IReadOnlyList<ChannelSubscription> joined,
        DateTimeOffset at,
        DeliveryPostFilters filters,
        CancellationToken ct)
    {
        if (joined.Count == 0 || await PostgresPostExtractionRepository.ReadDoneListingAsync(connection, transaction, post.Id,
                PostTagsContent.Hash(post.Base), ct) is not { } answer) return;

        var carrying = WithExtras(post, ListingAiExtras.Key, ListingAiExtras.Build(answer));
        string itemSuffix = ListingAiExtras.ItemSuffix(answer, post.Revision);
        foreach (var subscription in joined.Where(subscription => filters.IsPassing(subscription.FilterKey, carrying.Base) == true))
            await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, subscription.Id, carrying, DeliveryEventType.PostExtracted,
                null, null, "ingest", at, null, itemSuffix, ct);
    }

    private static PostModel WithExtras(
        PostModel post,
        string key,
        JsonElement extras)
    {
        return post with { Base = post.Base with { Extras = new Dictionary<string, JsonElement>(post.Base.Extras) { [key] = extras } } };
    }

    /// <summary>Judges a post by the active selector subscriptions, in as many reads for one as for all.</summary>
    /// <param name="connection">The connection the reads run on.</param>
    /// <param name="transaction">The post write's transaction.</param>
    /// <param name="post">The post after the write.</param>
    /// <param name="before">The post before the write, judged too, or null.</param>
    /// <param name="foundBy">The pipelines a selector must name to be asked, or null to ask all.</param>
    /// <param name="ct">Cancels the reads.</param>
    private static async Task<IReadOnlyList<JudgedSelector>> JudgeSelectorsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        PostModel? before,
        IReadOnlyCollection<Guid>? foundBy,
        CancellationToken ct)
    {
        var selectors = (await PostgresSelectorRepository.ReadSelectorsAsync(connection, transaction, post.Id, ct))
            .Where(selector => foundBy is null || PostgresSelectorRepository.ToPipelineIds(selector.Selector).Any(foundBy.Contains)).ToList();

        if (selectors.Count == 0) return [];

        var publishers = await PostgresSelectorRepository.ReadContentPublishersAsync(connection, transaction, ct);
        var sections = await PostgresSelectorRepository.ReadSectionsAsync(connection, transaction, selectors.Select(selector => selector.Selector),
            post.Links.Concat(before?.Links ?? []).Select(link => link.Id), ct);
        var facts = PostgresSelectorRepository.ToSelectorFacts(post, publishers);
        var factsBefore = before is null ? null : PostgresSelectorRepository.ToSelectorFacts(before, publishers);

        SelectorEvaluation Evaluate(SelectorSubscription selector, SelectorPostFacts judged)
        {
            return SubscriptionSelectorMatcher.Evaluate(selector.Selector, judged, sections, selector.Schema, selector.Context);
        }

        return [.. selectors.Select(selector => new JudgedSelector(selector, Evaluate(selector, facts),
            factsBefore is not null && Evaluate(selector, factsBefore).VerdictType == SelectorVerdictType.Match))];
    }

    /// <summary>Appends a verdict on a post to each selector subscription that does not know it yet.</summary>
    /// <remarks>The item suffix tells one turn of a verdict from another at an unchanged revision.</remarks>
    private static async Task AppendSelectorVerdictsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostModel post,
        PostModel? before,
        IReadOnlyCollection<Guid>? foundBy,
        Guid? runId,
        Guid? linkId,
        DateTimeOffset at,
        string? itemSuffix,
        CancellationToken ct)
    {
        foreach (var (selector, evaluation, wasPassing) in await JudgeSelectorsAsync(connection, transaction, post, before, foundBy, ct))
        {
            // A pipeline the selector only excludes takes posts away, so a post that passes after its find passed before it.
            bool isKnown = wasPassing || foundBy is not null && !PostgresSelectorRepository.ToPipelineIds(selector.Selector.ContentSources.Include).Any(foundBy.Contains);
            if (ChannelDeliveryRules.IsVerdictNew(SubscriptionSelectorMatcher.IsPassing(evaluation.VerdictType), selector.WasSeen, selector.IsUnmatched, isKnown)
                && SubscriptionSelectorMatcher.Choose(DeliveryEventType.PostChanged, evaluation.VerdictType, selector.WasSeen, selector.IsUnmatched, isStateUpdated: false,
                    StatusOf(post), isReturning: false) is { } delivered)
                await PostgresSubscriptionRepository.AppendEventAsync(connection, transaction, selector.Id, post, delivered, runId, linkId, "ingest", at,
                    PostgresSelectorRepository.ToMatchedJson(selector.Version, evaluation), delivered == DeliveryEventType.PostNew ? null : itemSuffix, ct);
        }
    }

    /// <summary>Holds how many posts a write that covers many of them reads and writes at once.</summary>
    internal const int BackfillChunkSize = 200;
}
