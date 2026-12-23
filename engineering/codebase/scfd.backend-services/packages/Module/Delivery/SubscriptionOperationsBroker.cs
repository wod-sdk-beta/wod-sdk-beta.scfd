using System.Data;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Operates a selector subscription's cutover over PostgreSQL: diff, explain one post, adopt posts.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class SubscriptionOperationsBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    TimeProvider time,
    IEnumerable<IDeliveryPostFilter> filters,
    ListingFieldMaps listingMaps,
    ILogger<SubscriptionOperationsBroker> logger) : ISubscriptionOperationsBroker
{
    private const int DefaultDiffDays = 7;
    private const int MaxDiffItems = 1_000;
    private const int MaxTitleLength = 140;

    private static readonly IReadOnlyDictionary<string, string> NoContext = new Dictionary<string, string>();
    private static readonly PostEnvelope AdmissionEnvelope = new() { Extraction = new ExtractionStamp { NormVersion = "operations", RulesVersion = "operations" } };

    private readonly DeliveryPostFilters postFilters = new(filters, logger, time);

    /// <inheritdoc />
    public async Task<Result<SelectorDiffModel>> DiffAsync(SelectorDiffRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) return Invalid<SelectorDiffModel>("A diff needs its request.");
        if (string.IsNullOrWhiteSpace(request.FilterKey) || request.FilterKey.Length > 200 || !postFilters.HasMatch(request.FilterKey))
            return Invalid<SelectorDiffModel>("The requested post filter is not registered or its key is invalid.");
        if (request.Limit is < 1 or > MaxDiffItems) return Invalid<SelectorDiffModel>($"The limit must be between 1 and {MaxDiffItems}.");

        var now = time.GetUtcNow();
        var since = request.SinceUtc?.ToUniversalTime() ?? now.AddDays(-DefaultDiffDays);

        if (since > now) return Invalid<SelectorDiffModel>("The diff window cannot start in the future.");
        if (since < now.AddDays(-SelectorRules.MaxWindowDays))
            return Invalid<SelectorDiffModel>($"The diff window reaches at most {SelectorRules.MaxWindowDays} days back.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, request.SubscriptionId, cancellationToken);

        if (subscription is null) return Missing<SelectorDiffModel>("Subscription not found.");
        if (subscription.Selector is not { } selector || subscription.Version is not { } version)
            return Invalid<SelectorDiffModel>("Only a selector subscription can be compared with a filter.");

        var windowPosts = await PostgresSelectorRepository.CountWindowPostsAsync(connection, transaction, since, cancellationToken);

        if (windowPosts > SelectorRules.MaxWindowPosts)
            return Invalid<SelectorDiffModel>($"The window holds more than {SelectorRules.MaxWindowPosts} posts; narrow it.");

        var scope = await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, [selector], cancellationToken);
        var sources = await PostgresSelectorRepository.ReadContentSourceNamesAsync(connection, transaction, cancellationToken);
        var links = await PostgresSelectorRepository.ReadWindowLinksAsync(connection, transaction, since, scope.ContentPublishers, cancellationToken);
        var contentSourceOnly = new SubscriptionSelector { ContentSources = selector.ContentSources };
        bool anyContentSourceClause = selector.ContentSources.Include.Count > 0 || selector.ContentSources.Exclude.Count > 0;

        int posts = 0, outOfScope = 0, both = 0, filterOnly = 0, selectorOnly = 0, neither = 0, pending = 0, undecided = 0;
        var filterOnlyItems = new List<SelectorDiffItem>();
        var selectorOnlyItems = new List<SelectorDiffItem>();
        var pendingItems = new List<SelectorDiffItem>();
        foreach (var (postId, baseJson, provenanceJson) in await PostgresSelectorRepository.ReadWindowRowsAsync(connection, transaction, since, cancellationToken))
        {
            posts++;
            var postLinks = links.TryGetValue(postId, out var found) ? found : [];
            var admitted = anyContentSourceClause ? Admitted(postLinks, contentSourceOnly, scope.Sections) : postLinks;

            if (admitted.Count == 0)
            {
                outOfScope++;
                continue;
            }

            var envelope = StoreJson.Read(baseJson, new PostEnvelope { Extraction = new ExtractionStamp { NormVersion = "unknown", RulesVersion = "unknown" } });
            var provenance = StoreJson.Read(provenanceJson, new Dictionary<string, Guid>());
            Guid? primary = provenance.TryGetValue("title", out var titleLink) ? titleLink : null;
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector,
                new SelectorPostFacts { Envelope = envelope, Links = postLinks, PrimaryLinkId = primary }, scope.Sections, subscription.Schema, subscription.Context);
            bool? filter = postFilters.IsPassing(request.FilterKey, envelope);
            bool selectorPasses = evaluation.VerdictType == SelectorVerdictType.Match;

            if (evaluation.VerdictType == SelectorVerdictType.Pending)
            {
                pending++;
                if (request.ShouldIncludeItems && request.ShouldIncludePending) pendingItems.Add(Item(postId, envelope, admitted, primary, sources, filter, evaluation));
            }
            else if (filter is null) undecided++;
            else if (filter == true && selectorPasses) both++;
            else if (filter == true)
            {
                filterOnly++;
                if (request.ShouldIncludeItems) filterOnlyItems.Add(Item(postId, envelope, admitted, primary, sources, filter, evaluation));
            }
            else if (selectorPasses)
            {
                selectorOnly++;
                if (request.ShouldIncludeItems) selectorOnlyItems.Add(Item(postId, envelope, admitted, primary, sources, filter, evaluation));
            }
            else neither++;
        }
        await transaction.CommitAsync(cancellationToken);

        return Result<SelectorDiffModel>.Ok(new SelectorDiffModel
        {
            Subscription = subscription.Name ?? subscription.Id.ToString(), SelectorVersion = version, FilterKey = request.FilterKey, SinceUtc = since,
            Posts = posts, OutOfScope = outOfScope, Both = both, FilterOnly = filterOnly, SelectorOnly = selectorOnly, Neither = neither,
            Pending = pending, FilterUndecided = undecided,
            Items = [.. InPostOrder(filterOnlyItems).Concat(InPostOrder(selectorOnlyItems)).Concat(InPostOrder(pendingItems)).Take(request.ShouldIncludeItems ? request.Limit : 0)],
        });
    }

    /// <inheritdoc />
    public async Task<Result<SelectorExplainModel>> ExplainAsync(Guid subscriptionId, Guid postId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, subscriptionId, cancellationToken);

        if (subscription is null) return Missing<SelectorExplainModel>("Subscription not found.");
        if (subscription.Selector is not { } selector)
            return Invalid<SelectorExplainModel>("Only a selector subscription has a verdict to explain.");
        if (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, cancellationToken) is not { } post)
            return Missing<SelectorExplainModel>("Post not found in the subscription's container.");

        var scope = await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, [selector], cancellationToken);
        var evaluation = SubscriptionSelectorMatcher.Evaluate(
            selector, PostgresSelectorRepository.Facts(post, scope.ContentPublishers), scope.Sections, subscription.Schema, subscription.Context);
        var newest = await PostgresSubscriptionRepository.ReadNewestContentTypeAsync(connection, transaction, subscriptionId, postId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var tags = Describe(post.Base);
        return Result<SelectorExplainModel>.Ok(new SelectorExplainModel
        {
            PostId = post.Id, Revision = post.Revision,
            HeldStatus = newest is null ? PostHoldStatus.None : newest == DeliveryEventType.PostUnmatched.ToText() ? PostHoldStatus.Unmatched : PostHoldStatus.Held,
            VerdictType = evaluation.VerdictType, Clauses = evaluation.Clauses, Context = evaluation.Context,
            SubjectType = tags.SubjectType, Domains = tags.Domains, Topics = tags.Topics,
        });
    }

    /// <inheritdoc />
    public async Task<Result<SelectorAdoptModel>> AdoptAsync(SelectorAdoptRequest request, CancellationToken cancellationToken = default)
    {
        if (request?.FromSubscriptionIds is null) return Invalid<SelectorAdoptModel>("An adoption needs the subscriptions to adopt from.");

        var from = request.FromSubscriptionIds.Distinct().ToArray();

        if (from.Length == 0) return Invalid<SelectorAdoptModel>("An adoption needs at least one subscription to adopt from.");
        if (from.Contains(request.IntoSubscriptionId)) return Invalid<SelectorAdoptModel>("A subscription cannot adopt its own posts.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var into = await PostgresSubscriptionRepository.ReadRowAsync(connection, null, request.IntoSubscriptionId, cancellationToken);

        if (into is null) return Missing<SelectorAdoptModel>("Subscription not found.");
        if (into.Selector is not { } selector || into.Version is not { } version)
            return Invalid<SelectorAdoptModel>("Only a selector subscription adopts posts.");
        if (into.Status != "active") return Conflict<SelectorAdoptModel>("Only an active selector subscription adopts posts.");

        var sources = await PostgresSubscriptionRepository.ReadTenantsAsync(connection, null, from, cancellationToken);
        foreach (var id in from)
        {
            if (!sources.TryGetValue(id, out var sourceTenantId)) return Missing<SelectorAdoptModel>($"Subscription {id} not found.");
            if (sourceTenantId != into.TenantId)
                return Invalid<SelectorAdoptModel>("Every subscription of an adoption belongs to one tenant.");
        }

        // The posts lock stops every post write, so the reading and judging run before it and only what moved runs again.
        var judge = new SelectorJudge(connection, listingMaps, selector, into.Schema, into.Context);
        var early = await PostgresSubscriptionRepository.ReadAdoptionCandidatesAsync(connection, null, into.Id, from, cancellationToken);
        await judge.JudgeAsync(null, early.Where(candidate => !candidate.WasSeen), cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.LockPostsAsync(transaction, cancellationToken);

        if (await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, into.Id, cancellationToken) is not { Status: "active" } current || current.Version != version)
            return Conflict<SelectorAdoptModel>("The subscription changed while its posts were judged; adopt again.");

        var candidates = await PostgresSubscriptionRepository.ReadAdoptionCandidatesAsync(connection, transaction, into.Id, from, cancellationToken);
        await judge.JudgeAsync(transaction, candidates.Where(candidate => !candidate.WasSeen), cancellationToken);
        var now = Now();
        int considered = 0, alreadyHeld = 0, pending = 0;
        var outcomes = new List<SelectorOutcome>();
        foreach (var candidate in candidates)
        {
            considered++;
            if (candidate.WasSeen) alreadyHeld++;
            else if (judge.Find(candidate.PostId) is not { } verdict || verdict == SelectorVerdictType.Pending) pending++;
            else outcomes.Add(verdict == SelectorVerdictType.Match ? new(candidate.PostId, DeliveryEventType.PostNew, "backfill")
                : new(candidate.PostId, DeliveryEventType.PostUnmatched, "resync"));
        }
        var written = await judge.AppendRangeAsync(transaction, into.Id, version, outcomes, now, cancellationToken);
        var (added, unmatched) = (written.GetValueOrDefault(DeliveryEventType.PostNew), written.GetValueOrDefault(DeliveryEventType.PostUnmatched));

        if (request.IsDryRun) await transaction.RollbackAsync(cancellationToken);
        else await transaction.CommitAsync(cancellationToken);

        return Result<SelectorAdoptModel>.Ok(new SelectorAdoptModel
        {
            Considered = considered, AlreadyHeld = alreadyHeld, Unmatched = unmatched, New = added, Pending = pending, IsDryRun = request.IsDryRun,
        });
    }

    /// <summary>Lists the links a selector's sources admit, over the sources alone; none means out of scope.</summary>
    private static IReadOnlyList<SelectorLink> Admitted(IReadOnlyList<SelectorLink> links, SubscriptionSelector contentSourceOnly,
        IReadOnlyDictionary<Guid, SelectorSection> sections) =>
        [.. links.Where(link => SubscriptionSelectorMatcher.Evaluate(contentSourceOnly, new SelectorPostFacts { Envelope = AdmissionEnvelope, Links = [link] },
            sections, null, NoContext).VerdictType == SelectorVerdictType.Match)];

    private static SelectorDiffItem Item(Guid postId, PostEnvelope envelope, IReadOnlyList<SelectorLink> admitted, Guid? primary,
        IReadOnlyDictionary<Guid, string> sources, bool? filter, SelectorEvaluation evaluation)
    {
        var contextLink = admitted.FirstOrDefault(link => link.LinkId == primary) ?? admitted[0];
        var tags = Describe(envelope);
        return new SelectorDiffItem
        {
            PostId = postId, ContentSource = sources.GetValueOrDefault(contextLink.ContentSourceId), Title = Clean(envelope.Title), TitleEn = Clean(TitleEn(envelope)),
            Filter = filter is null ? "undecided" : filter == true ? "yes" : "no", SelectorVerdictType = evaluation.VerdictType, Clauses = evaluation.Clauses,
            SubjectType = tags.SubjectType, Domains = tags.Domains, Topics = tags.Topics, Timeframe = tags.Timeframe,
        };
    }

    /// <summary>Orders items by post id as PostgreSQL orders the uuid, so a listing reads oldest post first.</summary>
    private static IEnumerable<SelectorDiffItem> InPostOrder(IEnumerable<SelectorDiffItem> items) =>
        items.OrderBy(item => item.PostId.ToString("N"), StringComparer.Ordinal);

    /// <summary>Reads the envelope's Layer 1 tags: subject type, most specific domains, topics and timeframe.</summary>
    private static (string? SubjectType, IReadOnlyList<string> Domains, IReadOnlyList<string> Topics, string? Timeframe) Describe(PostEnvelope envelope)
    {
        var small = envelope.Tags.Where(SelectorRules.IsAnswerTag).Select(tag => tag.Tag).ToList();
        return (Values(small, PostTagsConstants.TypeTagPrefix).FirstOrDefault(), SelectorRules.MostSpecific(Values(small, PostTagsConstants.DomainTagPrefix)),
            [.. Values(small, PostTagsConstants.TopicTagPrefix).Distinct(StringComparer.Ordinal)], Values(small, PostTagsConstants.TimeframeTagPrefix).FirstOrDefault());
    }

    private static IEnumerable<string> Values(IEnumerable<string> tags, string prefix) =>
        tags.Where(tag => tag.StartsWith(prefix, StringComparison.Ordinal)).Select(tag => tag[prefix.Length..]);

    private static string? TitleEn(PostEnvelope envelope) =>
        envelope.Extras.TryGetValue(PostTagsConstants.ExtrasNamespace, out var tags) && tags.ValueKind == JsonValueKind.Object
            && tags.TryGetProperty("titleEn", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null;

    /// <summary>Replaces the contacts in a title and cuts it to <see cref="MaxTitleLength"/> characters.</summary>
    internal static string? Clean(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;

        return TextExtensions.Cut(PostExtractionValidation.Scrub(title.Trim()), MaxTitleLength);
    }

    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static Result<T> Invalid<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Validation(message));
    private static Result<T> Conflict<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Conflict(message));
    private static Result<T> Missing<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.NotFound(message));
}
