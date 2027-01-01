using System.Data;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Operates a selector subscription's cutover over PostgreSQL: diff, explain one post, adopt posts.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class SubscriptionOperationsBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock,
    IEnumerable<IDeliveryPostFilter> filters,
    ListingFieldMaps listingMaps,
    PostExtractionGate extraction,
    IValidator<SelectorDiffRequest> diffValidator,
    IValidator<SelectorAdoptRequest> adoptValidator,
    ILogger<SubscriptionOperationsBroker> logger) : ISubscriptionOperationsBroker
{
    private const int DefaultDiffDays = 7;
    private const int MaxTitleLength = 140;

    private static readonly IReadOnlyDictionary<string, string> NoContext = new Dictionary<string, string>();
    private static readonly PostEnvelope AdmissionEnvelope = new() { Extraction = new ExtractionStamp { NormVersion = "operations", RulesVersion = "operations" } };

    private readonly DeliveryPostFilters _postFilters = new(filters, logger, clock);

    /// <inheritdoc />
    public async Task<Result<SelectorDiffModel>> DiffAsync(SelectorDiffRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) return Result<SelectorDiffModel>.Fail(SubscriptionOperationErrorTexts.DiffRequired.ToError(AppErrorType.Validation));
        if (diffValidator.Check(request) is { } invalid) return Result<SelectorDiffModel>.Fail(invalid);

        var since = request.SinceUtc?.ToUniversalTime() ?? clock.UtcNow.AddDays(-DefaultDiffDays);
        var wanted = await extraction.WantedAsync(cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, request.SubscriptionId, cancellationToken);

        if (subscription is null) return Result<SelectorDiffModel>.Fail(SubscriptionErrors.NotFound());
        if (subscription.Selector is not { } selector || subscription.Version is not { } version)
            return Result<SelectorDiffModel>.Fail(SubscriptionOperationErrorTexts.DiffNeedsSelector.ToError(AppErrorType.Validation));

        var windowPosts = await PostgresSelectorRepository.CountWindowPostsAsync(connection, transaction, since, cancellationToken);

        if (windowPosts > SelectorRules.MaxWindowPosts)
            return Result<SelectorDiffModel>.Fail(SubscriptionOperationErrorTexts.DiffWindowTooLarge.ToError(AppErrorType.Validation,
                [("max", SelectorRules.MaxWindowPosts)]));

        var publishers = await PostgresSelectorRepository.ReadContentPublishersAsync(connection, transaction, cancellationToken);
        var sources = await PostgresSelectorRepository.ReadContentSourceNamesAsync(connection, transaction, cancellationToken);
        var links = await PostgresSelectorRepository.ReadWindowLinksAsync(connection, transaction, since, publishers, cancellationToken);
        var sections = await PostgresSelectorRepository.ReadSectionsAsync(connection, transaction, [selector], links.Values.SelectMany(list => list).Select(link => link.LinkId), cancellationToken);
        var contentSourceOnly = new SubscriptionSelector { ContentSources = selector.ContentSources };
        bool anyContentSourceClause = selector.ContentSources.Include.Count > 0 || selector.ContentSources.Exclude.Count > 0;

        int posts = 0, outOfScope = 0, both = 0, filterOnly = 0, selectorOnly = 0, neither = 0, pending = 0, undecided = 0;
        var filterOnlyItems = new List<SelectorDiffItem>();
        var selectorOnlyItems = new List<SelectorDiffItem>();
        var pendingItems = new List<SelectorDiffItem>();
        var passed = new List<(Guid Id, IReadOnlyList<PostTag> Tags)>();
        foreach (var (postId, storedBase, storedProvenance) in await PostgresSelectorRepository.ReadWindowRowsAsync(connection, transaction, since, cancellationToken))
        {
            posts++;
            var postLinks = links.TryGetValue(postId, out var found) ? found : [];
            var admitted = anyContentSourceClause ? Admitted(postLinks, contentSourceOnly, sections) : postLinks;

            if (admitted.Count == 0)
            {
                outOfScope++;
                continue;
            }

            var envelope = StoreJson.Deserialize<PostEnvelope>(storedBase, JsonOptionsConstants.Default) ?? PostgresPostRepository.GetEmptyEnvelope();
            var provenance = StoreJson.Deserialize<Dictionary<string, Guid>>(storedProvenance, JsonOptionsConstants.Default) ?? [];
            Guid? primary = provenance.TryGetValue("title", out var titleLink) ? titleLink : null;
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector,
                new SelectorPostFacts { Envelope = envelope, Links = postLinks, PrimaryLinkId = primary }, sections, subscription.Schema, subscription.Context);
            bool? filter = _postFilters.IsPassing(request.FilterKey, envelope);
            bool selectorPasses = evaluation.VerdictType == SelectorVerdictType.Match;
            if (selectorPasses) passed.Add((postId, envelope.Tags));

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
        var unasked = await PostgresSubscriptionPreviewReadRepository.ReadUnaskedAsync(connection, transaction, passed, wanted, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<SelectorDiffModel>.Ok(new SelectorDiffModel
        {
            Subscription = subscription.Name ?? subscription.Id.ToString(), SelectorVersion = version, FilterKey = request.FilterKey, SinceUtc = since,
            Posts = posts, OutOfScope = outOfScope, Both = both, FilterOnly = filterOnly, SelectorOnly = selectorOnly, Unextracted = unasked.Count, Neither = neither,
            Pending = pending, FilterUndecided = undecided,
            Items = [.. InPostOrder(filterOnlyItems).Concat(InPostOrder(selectorOnlyItems)).Concat(InPostOrder(pendingItems)).Take(request.ShouldIncludeItems ? request.Limit : 0)],
        });
    }

    /// <inheritdoc />
    public async Task<Result<SelectorExplainModel>> ExplainAsync(
        Guid subscriptionId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, subscriptionId, cancellationToken);

        if (subscription is null) return Result<SelectorExplainModel>.Fail(SubscriptionErrors.NotFound());
        if (subscription.Selector is not { } selector)
            return Result<SelectorExplainModel>.Fail(SubscriptionOperationErrorTexts.ExplainNeedsSelector.ToError(AppErrorType.Validation));
        if (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, cancellationToken) is not { } post)
            return Result<SelectorExplainModel>.Fail(PostErrors.NotFound());

        var publishers = await PostgresSelectorRepository.ReadContentPublishersAsync(connection, transaction, cancellationToken);
        var sections = await PostgresSelectorRepository.ReadSectionsAsync(connection, transaction, [selector], post.Links.Select(link => link.Id), cancellationToken);
        var evaluation = SubscriptionSelectorMatcher.Evaluate(
            selector, PostgresSelectorRepository.ToSelectorFacts(post, publishers), sections, subscription.Schema, subscription.Context);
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
        if (request is null)
            return Result<SelectorAdoptModel>.Fail(SubscriptionOperationErrorTexts.AdoptionSourcesRequired.ToError(AppErrorType.Validation));
        if (adoptValidator.Check(request) is { } invalid) return Result<SelectorAdoptModel>.Fail(invalid);

        var from = request.FromSubscriptionIds.Distinct().ToArray();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var into = await PostgresSubscriptionRepository.ReadRowAsync(connection, null, request.IntoSubscriptionId, cancellationToken);

        if (into is null) return Result<SelectorAdoptModel>.Fail(SubscriptionErrors.NotFound());
        if (into.Selector is not { } selector || into.Version is not { } version)
            return Result<SelectorAdoptModel>.Fail(SubscriptionOperationErrorTexts.AdoptionNeedsSelector.ToError(AppErrorType.Validation));
        if (into.Status != "active")
            return Result<SelectorAdoptModel>.Fail(SubscriptionOperationErrorTexts.AdoptionNeedsActive.ToError(AppErrorType.Conflict));

        var sources = await PostgresSubscriptionRepository.ReadTenantsAsync(connection, null, from, cancellationToken);
        foreach (var id in from)
        {
            if (!sources.TryGetValue(id, out var sourceTenantId))
                return Result<SelectorAdoptModel>.Fail(SubscriptionOperationErrorTexts.AdoptionSourceNotFound.ToError(AppErrorType.NotFound, [("id", id)]));
            if (sourceTenantId != into.TenantId)
                return Result<SelectorAdoptModel>.Fail(SubscriptionOperationErrorTexts.AdoptionAcrossTenants.ToError(AppErrorType.Validation));
        }

        // The posts lock stops every post write, so the reading and judging run before it and only what moved runs again.
        var judge = new SelectorJudge(connection, listingMaps, selector, into.Schema, into.Context, isPreparing: false);
        var early = await PostgresSubscriptionRepository.ReadAdoptionCandidatesAsync(connection, null, into.Id, from, cancellationToken);
        await judge.JudgeAsync(null, [.. early.Where(candidate => !candidate.WasSeen)], cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.LockPostsAsync(transaction, cancellationToken);

        if (await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, into.Id, cancellationToken) is not { Status: "active" } current || current.Version != version)
            return Result<SelectorAdoptModel>.Fail(SubscriptionOperationErrorTexts.AdoptionOutdated.ToError(AppErrorType.Conflict));

        var candidates = await PostgresSubscriptionRepository.ReadAdoptionCandidatesAsync(connection, transaction, into.Id, from, cancellationToken);
        await judge.JudgeAsync(transaction, [.. candidates.Where(candidate => !candidate.WasSeen)], cancellationToken);
        var now = clock.UtcNow;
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
    private static IReadOnlyList<SelectorLink> Admitted(
        IReadOnlyList<SelectorLink> links,
        SubscriptionSelector contentSourceOnly,
        IReadOnlyDictionary<Guid, SelectorSection> sections)
    {
        return [.. links.Where(link => SubscriptionSelectorMatcher.Evaluate(contentSourceOnly, new SelectorPostFacts { Envelope = AdmissionEnvelope, Links = [link] },
            sections, null, NoContext).VerdictType == SelectorVerdictType.Match)];
    }

    private static SelectorDiffItem Item(
        Guid postId,
        PostEnvelope envelope,
        IReadOnlyList<SelectorLink> admitted,
        Guid? primary,
        IReadOnlyDictionary<Guid, string> sources,
        bool? filter,
        SelectorEvaluation evaluation)
    {
        var contextLink = admitted.FirstOrDefault(link => link.LinkId == primary) ?? admitted[0];
        var tags = Describe(envelope);
        return new SelectorDiffItem
        {
            PostId = postId, ContentSource = sources.GetValueOrDefault(contextLink.ContentSourceId), Title = Clean(envelope.Title), TitleEn = Clean(PostTagsOverlay.TitleEn(envelope.Extras)),
            Filter = filter is null ? "undecided" : filter == true ? "yes" : "no", SelectorVerdictType = evaluation.VerdictType, Clauses = evaluation.Clauses,
            SubjectType = tags.SubjectType, Domains = tags.Domains, Topics = tags.Topics, Timeframe = tags.Timeframe,
        };
    }

    /// <summary>Orders items by post id as PostgreSQL orders the uuid, so a listing reads oldest post first.</summary>
    private static IEnumerable<SelectorDiffItem> InPostOrder(IEnumerable<SelectorDiffItem> items)
    {
        return items.OrderBy(item => item.PostId.ToString("N"), StringComparer.Ordinal);
    }

    /// <summary>Reads the envelope's Layer 1 tags: subject type, most specific domains, topics and timeframe.</summary>
    private static (
        string? SubjectType,
        IReadOnlyList<string> Domains,
        IReadOnlyList<string> Topics,
        string? Timeframe
    ) Describe(PostEnvelope envelope)
    {
        var small = envelope.Tags.Where(SelectorRules.IsAnswerTag).Select(tag => tag.Tag).ToList();
        return (Values(small, PostTagsConstants.TypeTagPrefix).FirstOrDefault(), SelectorRules.MostSpecific(Values(small, PostTagsConstants.DomainTagPrefix)),
            [.. Values(small, PostTagsConstants.TopicTagPrefix).Distinct(StringComparer.Ordinal)], Values(small, PostTagsConstants.TimeframeTagPrefix).FirstOrDefault());
    }

    private static IEnumerable<string> Values(IEnumerable<string> tags, string prefix)
    {
        return tags.Where(tag => tag.StartsWith(prefix, StringComparison.Ordinal)).Select(tag => tag[prefix.Length..]);
    }

    /// <summary>Replaces the contacts in a title and cuts it to <see cref="MaxTitleLength"/> characters.</summary>
    internal static string? Clean(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;

        return TextExtensions.Cut(PostExtractionValidation.Scrub(title.Trim()), MaxTitleLength);
    }
}
