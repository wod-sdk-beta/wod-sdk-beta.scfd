using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Implements pull subscriptions over a <see cref="FakePostBroker"/>, by the module's rules.</summary>
public sealed class FakeDeliveryBroker : IDeliveryBroker
{
    private readonly FakePostBroker _posts;
    private readonly IRegistrationBroker _registry;
    private readonly IUtcClock _clock;
    private readonly Dictionary<string, IDeliveryPostFilter> _postFilters;
    private readonly Dictionary<Guid, Entry> _subscriptions = [];
    private readonly Dictionary<Guid, PostModel> _known;
    private readonly IValidator<SubscriptionDeclaration> _declarationValidator;
    private readonly IValidator<SelectorUpdate> _updateValidator;
    private readonly IValidator<SubscriptionStateUpdate> _stateValidator = Adapt(new SubscriptionStateUpdateValidator());
    private readonly IValidator<DeliveryEventPage> _pageValidator = Adapt(new DeliveryEventPageValidator());

    /// <summary>Creates a fake over the same registry and post store used by the consumer's other tests.</summary>
    public FakeDeliveryBroker(
        FakePostBroker posts,
        IRegistrationBroker registry,
        IUtcClock clock)
        : this(posts, registry, clock, null) { }

    /// <summary>Creates a fake with the host's optional subscription filters.</summary>
    public FakeDeliveryBroker(
        FakePostBroker posts,
        IRegistrationBroker registry,
        IUtcClock clock,
        IEnumerable<IDeliveryPostFilter>? filters)
    {
        _posts = posts; _registry = registry; _clock = clock;
        _postFilters = (filters ?? []).ToDictionary(filter => filter.Key, StringComparer.Ordinal);
        _declarationValidator = Adapt(new SubscriptionDeclarationValidator(clock, new FakeDeliveryCapabilities(_postFilters)));
        _updateValidator = Adapt(new SelectorUpdateValidator(clock));

        lock (posts.Gate) _known = posts.Snapshot().ToDictionary(post => post.Id);

        posts.Updated += (post, before, type, runId, linkId) => Observe(post, before, type, runId, linkId);
        posts.Captured += ObserveCapture;
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default)
    {
        if (declaration is null) return Result<SubscriptionModel>.Fail(SubscriptionErrors.DeclarationRequired());
        if (_declarationValidator.Check(declaration) is { } invalid) return Result<SubscriptionModel>.Fail(invalid);
        if (declaration.Selector is not null) return await SubscribeSelectorAsync(declaration, cancellationToken);

        var pipelineId = declaration.PipelineId!.Value;
        if (await _registry.GetTenantAsync(declaration.TenantId, cancellationToken) is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.TenantInactive());
        if (await _registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.PipelineNotFound());

        lock (_posts.Gate)
        {
            if (_subscriptions.Values.Any(entry => IsSameChannel(entry.Subscription, declaration)))
                return Result<SubscriptionModel>.Fail(SubscriptionErrors.ChannelTaken());

            var now = _clock.UtcNow;
            var subscription = new SubscriptionModel
            {
                Id = Guid.CreateVersion7(now), TenantId = declaration.TenantId, PipelineId = pipelineId, Type = SubscriptionType.Channel,
                ModeType = DeliveryModeType.Pull, Context = CopyContext(declaration.Context),
                Schema = declaration.Schema, FilterKey = declaration.FilterKey, BackfillModeType = declaration.BackfillModeType, Status = SubscriptionStatus.Active, CreatedAtUtc = now,
            };
            var entry = new Entry(subscription);
            _subscriptions.Add(subscription.Id, entry);
            if (declaration.BackfillModeType != BackfillModeType.None)
                foreach (var post in _posts.Snapshot().Where(post => IsDeliverable(post) && _posts.LinkIds(post, pipeline).Any()
                             && (declaration.BackfillSinceUtc is null || post.FirstSeenAtUtc >= declaration.BackfillSinceUtc)).OrderBy(post => post.Id))
                    AppendChannel(entry, post, DeliveryEventType.PostNew, isArriving: true, null, null, "backfill");

            return Result<SubscriptionModel>.Ok(subscription);
        }
    }

    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_posts.Gate) return Task.FromResult(_subscriptions.TryGetValue(subscriptionId, out var entry)
            ? Result<SubscriptionModel>.Ok(WithLag(entry)) : Result<SubscriptionModel>.Fail(SubscriptionErrors.NotFound()));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SubscriptionModel>>> GetAllSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_posts.Gate) return Task.FromResult(Result<IReadOnlyList<SubscriptionModel>>.Ok(_subscriptions.Values.Select(WithLag)
            .Where(subscription => tenantId is null || subscription.TenantId == tenantId).OrderBy(subscription => subscription.CreatedAtUtc).ThenBy(subscription => subscription.Id).ToArray()));
    }

    /// <inheritdoc />
    public Task<Result<CursorPage<DeliveryEvent>>> PullAsync(
        Guid subscriptionId,
        string? cursor = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_posts.Gate)
        {
            if (!_subscriptions.TryGetValue(subscriptionId, out var entry))
                return Task.FromResult(Result<CursorPage<DeliveryEvent>>.Fail(SubscriptionErrors.NotFound()));
            if (_pageValidator.Check(new DeliveryEventPage(limit)) is { } invalid)
                return Task.FromResult(Result<CursorPage<DeliveryEvent>>.Fail(invalid));
            if (!TryCursor(subscriptionId, cursor, out var offset))
                return Task.FromResult(Result<CursorPage<DeliveryEvent>>.Fail(SubscriptionErrorTexts.CursorInvalid.ToFieldError("Cursor")));

            var data = entry.Events.Skip(offset).Take(limit).Select(item => Rendered(entry, item)).ToArray();
            entry.LastReadAtUtc = _clock.UtcNow;
            entry.Read = Math.Max(entry.Read, Math.Min(offset + data.Length, entry.Events.Count));
            return Task.FromResult(Result<CursorPage<DeliveryEvent>>.Ok(new CursorPage<DeliveryEvent>
            {
                Data = data, Next = data.Length == 0 && cursor is not null ? cursor : Encode(subscriptionId, offset + data.Length), HasMore = offset + data.Length < entry.Events.Count,
            }));
        }
    }

    /// <inheritdoc />
    public async Task<Result<SelectorUpdateModel>> SetSelectorAsync(
        Guid subscriptionId,
        SelectorUpdate update,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (update is null) return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.SelectorRequired());

        Entry? found;

        lock (_posts.Gate) _subscriptions.TryGetValue(subscriptionId, out found);

        if (found is null) return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.NotFound());
        if (found.Subscription.Type != SubscriptionType.Selector) return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.NotASelector());
        if (found.Subscription.Status == SubscriptionStatus.Archived)
            return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.ArchivedSelectorLocked());
        if (_updateValidator.Check(update) is { } invalid) return Result<SelectorUpdateModel>.Fail(invalid);

        var selector = SelectorRules.Normalize(update.Selector);

        if (await FindUnknownReferenceAsync(_registry, selector, cancellationToken) is { } unknown)
            return Result<SelectorUpdateModel>.Fail(unknown);

        lock (_posts.Gate)
        {
            var entry = found;

            if (entry.Subscription.Status == SubscriptionStatus.Archived)
                return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.ArchivedSelectorLocked());

            var now = _clock.UtcNow;
            var window = update.WindowSinceUtc?.ToUniversalTime() ?? now.AddDays(-SelectorRules.DefaultWindowDays);

            if (IsSame(selector, entry.Subscription.Selector!))
                return Result<SelectorUpdateModel>.Ok(new SelectorUpdateModel { Subscription = entry.Subscription, IsUpdated = false });

            var candidates = _posts.Snapshot().Where(post => post.MergedInto is null
                    && (entry.Events.Any(item => item.PostId == post.Id) || (IsDeliverable(post) && post.LastUpdatedAtUtc >= window)))
                .OrderBy(post => post.FirstSeenAtUtc).ThenBy(post => post.Id).ToList();

            if (candidates.Count(post => entry.Events.All(item => item.PostId != post.Id)) > SelectorRules.MaxWindowPosts)
                return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.WindowTooLarge());

            int version = entry.Subscription.SelectorVersion!.Value + 1;
            entry.Subscription = entry.Subscription with { Selector = selector, SelectorVersion = version };
            var scope = ReadScope(_registry, _posts, [selector], candidates);
            string suffix = $":s{version}";
            int considered = 0, newMatches = 0, unmatched = 0, rematched = 0, pending = 0;
            foreach (var post in candidates)
            {
                considered++;
                var evaluation = SubscriptionSelectorMatcher.Evaluate(selector, Facts(post, scope.ContentPublishers), scope.Sections, entry.Subscription.Schema, entry.Subscription.Context);

                if (evaluation.VerdictType == SelectorVerdictType.Pending) { pending++; continue; }

                var (wasSeen, wasUnmatched, _) = History(entry, post);
                var (type, reason) = !wasSeen ? (evaluation.VerdictType == SelectorVerdictType.Match ? DeliveryEventType.PostNew : (DeliveryEventType?)null, "backfill")
                    : !wasUnmatched ? (evaluation.VerdictType == SelectorVerdictType.NoMatch ? DeliveryEventType.PostUnmatched : (DeliveryEventType?)null, "resync")
                    : (evaluation.VerdictType == SelectorVerdictType.Match ? DeliveryEventType.PostChanged : (DeliveryEventType?)null, "resync");

                if (type is not { } appended || !AppendSelector(entry, post, appended, null, null, reason, version, evaluation, suffix)) continue;

                if (type == DeliveryEventType.PostNew) newMatches++;
                else if (type == DeliveryEventType.PostUnmatched) unmatched++;
                else rematched++;
            }

            return Result<SelectorUpdateModel>.Ok(new SelectorUpdateModel
            {
                Subscription = entry.Subscription, IsUpdated = true, WindowSinceUtc = window, Considered = considered, NewMatches = newMatches,
                Unmatched = unmatched, Rematched = rematched, Pending = pending,
            });
        }
    }

    /// <inheritdoc />
    public Task<Result<SubscriptionModel>> SetStateAsync(
        Guid subscriptionId,
        SubscriptionStatus state,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_stateValidator.Check(new SubscriptionStateUpdate { Status = state }) is { } invalid)
            return Task.FromResult(Result<SubscriptionModel>.Fail(invalid));

        lock (_posts.Gate)
        {
            if (!_subscriptions.TryGetValue(subscriptionId, out var entry))
                return Task.FromResult(Result<SubscriptionModel>.Fail(SubscriptionErrors.NotFound()));

            if (entry.Subscription.Status != state)
            {
                if (entry.Subscription.Status == SubscriptionStatus.Archived)
                    return Task.FromResult(Result<SubscriptionModel>.Fail(SubscriptionErrors.ArchivedIsFinal()));

                entry.Subscription = entry.Subscription with { Status = state };
            }

            return Task.FromResult(Result<SubscriptionModel>.Ok(entry.Subscription));
        }
    }

    /// <summary>Subscribes a tenant to a selector over the pool and backfills the posts it matches.</summary>
    private async Task<Result<SubscriptionModel>> SubscribeSelectorAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken)
    {
        var selector = SelectorRules.Normalize(declaration.Selector!);

        if (await _registry.GetTenantAsync(declaration.TenantId, cancellationToken) is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.TenantInactive());

        lock (_posts.Gate)
            if (IsNameTaken(declaration.TenantId, declaration.Name!))
                return Result<SubscriptionModel>.Fail(SubscriptionErrors.NameTaken(declaration.Name!));

        if (await FindUnknownReferenceAsync(_registry, selector, cancellationToken) is { } unknown)
            return Result<SubscriptionModel>.Fail(unknown);

        lock (_posts.Gate)
        {
            if (IsNameTaken(declaration.TenantId, declaration.Name!))
                return Result<SubscriptionModel>.Fail(SubscriptionErrors.NameTaken(declaration.Name!));

            var now = _clock.UtcNow;
            var subscription = new SubscriptionModel
            {
                Id = Guid.CreateVersion7(now), TenantId = declaration.TenantId, Type = SubscriptionType.Selector, PipelineId = null, Name = declaration.Name,
                Selector = selector, SelectorVersion = 1, ModeType = DeliveryModeType.Pull, Context = CopyContext(declaration.Context),
                Schema = declaration.Schema, BackfillModeType = declaration.BackfillModeType, Status = SubscriptionStatus.Active, CreatedAtUtc = now,
            };
            var entry = new Entry(subscription);
            _subscriptions.Add(subscription.Id, entry);
            if (declaration.BackfillModeType != BackfillModeType.None)
            {
                var since = declaration.BackfillModeType == BackfillModeType.Since ? declaration.BackfillSinceUtc : null;
                var candidates = _posts.Snapshot().Where(post => IsDeliverable(post) && (since is null || post.FirstSeenAtUtc >= since))
                    .OrderBy(post => post.FirstSeenAtUtc).ThenBy(post => post.Id).ToList();
                var scope = ReadScope(_registry, _posts, [selector], candidates);
                foreach (var post in candidates)
                {
                    var evaluation = SubscriptionSelectorMatcher.Evaluate(selector, Facts(post, scope.ContentPublishers), scope.Sections, subscription.Schema, subscription.Context);
                    if (evaluation.VerdictType == SelectorVerdictType.Match)
                        AppendSelector(entry, post, DeliveryEventType.PostNew, null, null, "backfill", 1, evaluation, string.Empty);
                }
            }

            return Result<SubscriptionModel>.Ok(subscription);
        }
    }

    /// <summary>Returns the subscription with how far behind its reader is; a test's pull is always the subscriber's.</summary>
    private static SubscriptionModel WithLag(Entry entry)
    {
        int waiting = entry.Events.Count - entry.Read;

        return entry.Subscription with
        {
            LastReadAtUtc = entry.LastReadAtUtc, Pending = Math.Min(waiting, DeliveryConstants.MaxPendingCount),
            HasMorePending = waiting > DeliveryConstants.MaxPendingCount, OldestPendingAtUtc = waiting > 0 ? entry.Events[entry.Read].OccurredAtUtc : null,
        };
    }

    private bool IsNameTaken(Guid tenantId, string name)
    {
        return _subscriptions.Values.Any(entry => entry.Subscription.TenantId == tenantId
            && entry.Subscription.Name == name && entry.Subscription.Status != SubscriptionStatus.Archived);
    }

    /// <summary>Tells whether a post a subscription never held may be delivered now.</summary>
    private static bool IsDeliverable(PostModel post)
    {
        return post.Status is PostStatus.Live or PostStatus.Suspect && post.MergedInto is null;
    }

    /// <summary>Returns the post's status, or null when it is merged into another post.</summary>
    private static PostStatus? StatusOf(PostModel post)
    {
        return post.MergedInto is null ? post.Status : null;
    }

    /// <summary>Appends a write that was no capture, and the verdicts a lifecycle write changed.</summary>
    private void Observe(
        PostModel post,
        PostStatus before,
        DeliveryEventType type,
        Guid? runId,
        Guid? linkId)
    {
        lock (_posts.Gate)
        {
            var previous = _known.GetValueOrDefault(post.Id);
            AppendWrite(post, before, type, [], runId, linkId);
            // A post an unmerge gives back was out of sight, so nothing of it counts as known.
            if (type is DeliveryEventType.LinkState or DeliveryEventType.PostUnmerged)
                AppendVerdicts(post, previous is { MergedInto: null } ? previous : null, runId, linkId);
            _known[post.Id] = post;
        }
    }

    private void ObserveCapture(
        PostModel post,
        PostStatus before,
        DeliveryEventType? type,
        IReadOnlyCollection<Guid> foundBy,
        Guid? runId,
        Guid? linkId)
    {
        lock (_posts.Gate)
        {
            if (type is { } appended) AppendWrite(post, before, appended, foundBy, runId, linkId);
            else if (foundBy.Count > 0 && IsDeliverable(post)) AppendFound(post, foundBy, runId, linkId);
            _known[post.Id] = post;
        }
    }

    /// <summary>Appends a post write to the channels that follow it, then to every selector.</summary>
    private void AppendWrite(
        PostModel post,
        PostStatus before,
        DeliveryEventType type,
        IReadOnlyCollection<Guid> foundBy,
        Guid? runId,
        Guid? linkId)
    {
        bool isReturning = ChannelDeliveryRules.IsReturning(before, StatusOf(post));
        foreach (var entry in Channels(post))
            AppendChannel(entry, post, type, isReturning || foundBy.Contains(entry.Subscription.PipelineId!.Value), runId, linkId, "ingest");

        foreach (var (entry, evaluation, _) in JudgeSelectors(post, null, null))
        {
            var (wasSeen, isUnmatched, isStateUpdated) = History(entry, post);
            if (SubscriptionSelectorMatcher.Choose(type, evaluation.VerdictType, wasSeen, isUnmatched, isStateUpdated, StatusOf(post), isReturning) is { } delivered)
                AppendSelector(entry, post, delivered, runId, linkId, "ingest", entry.Subscription.SelectorVersion!.Value, evaluation, string.Empty);
        }
    }

    /// <summary>Judges a post once more, as a content change, after a lifecycle write that changed its content.</summary>
    private void AppendVerdicts(
        PostModel post,
        PostModel? before,
        Guid? runId,
        Guid? linkId)
    {
        if (before is not null && ChannelDeliveryRules.HasSameContent(before, post, TestWireJson.Options)) return;

        bool isReturning = ChannelDeliveryRules.IsReturning(before?.Status ?? PostStatus.Gone, StatusOf(post));
        foreach (var entry in Channels(post))
        {
            var (wasSeen, isUnmatched, _) = History(entry, post);
            if (ChannelDeliveryRules.IsVerdictNew(Judge(entry, post), wasSeen, isUnmatched, before is not null && Judge(entry, before) == true))
                AppendChannel(entry, post, DeliveryEventType.PostChanged, isReturning, runId, linkId, "ingest");
        }
        AppendSelectorVerdicts(post, before, null, runId, linkId, string.Empty);
    }

    /// <summary>Appends an unchanged post to the subscriptions of the pipelines that found it only now.</summary>
    private void AppendFound(
        PostModel post,
        IReadOnlyCollection<Guid> foundBy,
        Guid? runId,
        Guid? linkId)
    {
        foreach (var entry in Channels(post).Where(entry => foundBy.Contains(entry.Subscription.PipelineId!.Value) && !History(entry, post).WasSeen))
            AppendChannel(entry, post, DeliveryEventType.PostNew, isArriving: true, runId, linkId, "ingest");
        AppendSelectorVerdicts(post, null, foundBy, runId, linkId, $":f{linkId:N}:{foundBy.First():N}");
    }

    private void AppendSelectorVerdicts(
        PostModel post,
        PostModel? before,
        IReadOnlyCollection<Guid>? foundBy,
        Guid? runId,
        Guid? linkId,
        string suffix)
    {
        foreach (var (entry, evaluation, wasPassing) in JudgeSelectors(post, before, foundBy))
        {
            var (wasSeen, isUnmatched, _) = History(entry, post);
            // A pipeline the selector only excludes takes posts away, so a post that passes after its find passed before it.
            bool isKnown = wasPassing || foundBy is not null
                && !entry.Subscription.Selector!.ContentSources.Include.Any(reference => reference.PipelineId is { } id && foundBy.Contains(id));
            if (ChannelDeliveryRules.IsVerdictNew(SubscriptionSelectorMatcher.IsPassing(evaluation.VerdictType), wasSeen, isUnmatched, isKnown)
                && SubscriptionSelectorMatcher.Choose(DeliveryEventType.PostChanged, evaluation.VerdictType, wasSeen, isUnmatched, isStateUpdated: false,
                    StatusOf(post), isReturning: false) is { } delivered)
                AppendSelector(entry, post, delivered, runId, linkId, "ingest", entry.Subscription.SelectorVersion!.Value, evaluation,
                    delivered == DeliveryEventType.PostNew ? string.Empty : suffix);
        }
    }

    /// <summary>Lists the active channels that hold the post or whose pipeline found it.</summary>
    private List<Entry> Channels(PostModel post)
    {
        return [.. _subscriptions.Values.Where(entry => entry.Subscription is { Type: SubscriptionType.Channel, Status: SubscriptionStatus.Active }
            && (entry.Events.Any(item => item.PostId == post.Id) || _posts.LinkIds(post, PipelineOf(entry)).Any()))];
    }

    /// <summary>Judges a post, and the one before the write, by the active selectors that name a given finder.</summary>
    private List<(Entry Entry, SelectorEvaluation Evaluation, bool WasPassing)> JudgeSelectors(
        PostModel post,
        PostModel? before,
        IReadOnlyCollection<Guid>? foundBy)
    {
        var selectors = _subscriptions.Values.Where(entry => entry.Subscription is { Type: SubscriptionType.Selector, Status: SubscriptionStatus.Active }
                && (foundBy is null || Refs(entry.Subscription.Selector!).Any(reference => reference.PipelineId is { } id && foundBy.Contains(id))))
            .OrderBy(entry => entry.Subscription.CreatedAtUtc).ThenBy(entry => entry.Subscription.Id).ToList();

        if (selectors.Count == 0) return [];

        var scope = ReadScope(_registry, _posts, selectors.Select(entry => entry.Subscription.Selector!), before is null ? [post] : [post, before]);

        SelectorEvaluation Evaluate(Entry entry, PostModel judged)
        {
            return SubscriptionSelectorMatcher.Evaluate(
                entry.Subscription.Selector!, Facts(judged, scope.ContentPublishers), scope.Sections, entry.Subscription.Schema, entry.Subscription.Context);
        }

        return [.. selectors.Select(entry => (entry, Evaluate(entry, post), before is not null && Evaluate(entry, before).VerdictType == SelectorVerdictType.Match))];
    }

    /// <summary>Reads a channel's pipeline as it stands now, so an edited section moves what the channel passes.</summary>
    /// <remarks>Runs under the post store's lock, where nothing can await; the registry fake answers at once.</remarks>
    private PipelineModel PipelineOf(Entry entry)
    {
        return ((Result<PipelineModel>.Success)_registry.GetPipelineAsync(entry.Subscription.PipelineId!.Value).GetAwaiter().GetResult()).Value;
    }

    /// <summary>Judges a post by a channel's section and filter; null when the filter is absent or threw.</summary>
    private bool? Judge(Entry entry, PostModel post)
    {
        var pipeline = PipelineOf(entry);
        bool isWithinSection = !pipeline.Scope.IsRestrictedToPath || post.Links.Any(link => link.ContentSourceId == pipeline.ContentSourceId && pipeline.Scope.HasUrl(link.Url));

        return isWithinSection ? IsPassing(entry.Subscription.FilterKey, post.Base) : false;
    }

    private void AppendChannel(
        Entry entry,
        PostModel post,
        DeliveryEventType type,
        bool isArriving,
        Guid? runId,
        Guid? linkId,
        string reason)
    {
        // A passing revision goes out; a held post's first failing one goes out once as post.unmatched.
        var previous = entry.Events.LastOrDefault(item => item.PostId == post.Id);
        var verdict = Judge(entry, post);
        var (wasSeen, isUnmatched, isStateUpdated) = History(entry, post);

        if (verdict == true && type == DeliveryEventType.PostChanged && previous is not null && !isStateUpdated && !isUnmatched
            && ShouldIgnoreTagOnlyUpdate(entry.Subscription.FilterKey) && IsTagOnlyUpdate(previous.Data!.Value, post)) return;

        if (ChannelDeliveryRules.Choose(type, verdict, wasSeen, isUnmatched, isStateUpdated, StatusOf(post), isArriving) is not { } delivered) return;

        type = delivered;
        var itemId = ItemId(post, type, string.Empty);

        if (entry.Events.Any(item => item.ItemId == itemId && item.Type == type)) return;

        entry.Events.Add(new DeliveryEvent
        {
            EventId = Guid.CreateVersion7(_clock.UtcNow), ItemId = itemId, SubscriptionId = entry.Subscription.Id, PipelineId = entry.Subscription.PipelineId, Type = type, OccurredAtUtc = _clock.UtcNow,
            PostId = post.Id, Revision = post.Revision, LinkId = linkId, RunId = runId, Reason = reason, Context = entry.Subscription.Context,
            Data = JsonSerializer.SerializeToElement(post, TestWireJson.Options),
        });
    }

    /// <summary>Appends a selector event with its verdict; a repeated item and type writes nothing.</summary>
    private bool AppendSelector(
        Entry entry,
        PostModel post,
        DeliveryEventType type,
        Guid? runId,
        Guid? linkId,
        string reason,
        int version,
        SelectorEvaluation evaluation,
        string suffix)
    {
        var itemId = ItemId(post, type, suffix);

        if (entry.Events.Any(item => item.ItemId == itemId && item.Type == type)) return false;

        var eventId = Guid.CreateVersion7(_clock.UtcNow);
        entry.Events.Add(new DeliveryEvent
        {
            EventId = eventId, ItemId = itemId, SubscriptionId = entry.Subscription.Id, Type = type, OccurredAtUtc = _clock.UtcNow,
            PostId = post.Id, Revision = post.Revision, LinkId = linkId, RunId = runId, Reason = reason, Context = entry.Subscription.Context,
            Match = new SubscriptionMatch { SelectorVersion = version, VerdictType = evaluation.VerdictType, Clauses = evaluation.Clauses },
            Data = JsonSerializer.SerializeToElement(post, TestWireJson.Options),
        });
        entry.MatchContexts[eventId] = evaluation.Context;
        return true;
    }

    /// <summary>Reads the log's state of a post, as the module's <c>previous</c> and <c>revision</c> do.</summary>
    private static (bool WasSeen, bool IsUnmatched, bool IsStateUpdated) History(Entry entry, PostModel post)
    {
        var previous = entry.Events.LastOrDefault(item => item.PostId == post.Id);
        var revision = entry.Events.LastOrDefault(item => item.PostId == post.Id && item.Type is DeliveryEventType.PostNew
            or DeliveryEventType.PostChanged or DeliveryEventType.PostExtracted or DeliveryEventType.PostUnmatched);
        return (previous is not null, revision?.Type == DeliveryEventType.PostUnmatched,
            previous?.Data?.GetProperty("status").GetString() != post.Status.ToString().ToLowerInvariant());
    }

    private bool? IsPassing(string? key, PostEnvelope envelope)
    {
        if (key is null) return true;
        if (!_postFilters.TryGetValue(key, out var filter)) return DeliveryTagFilter.IsValid(key) ? DeliveryTagFilter.IsMatch(key, envelope) : null;

        try { return filter.IsMatch(envelope); }
        catch (Exception) { return null; }
    }

    private bool ShouldIgnoreTagOnlyUpdate(string? key)
    {
        return key is not null && _postFilters.TryGetValue(key, out var filter) && filter.ShouldIgnoreTagOnlyUpdate;
    }

    private static bool IsTagOnlyUpdate(JsonElement received, PostModel current)
    {
        return ChannelDeliveryRules.IsTagOnlyUpdate(JsonObject.Create(received), JsonSerializer.SerializeToNode(current, TestWireJson.Options));
    }

    private static bool IsSameChannel(SubscriptionModel held, SubscriptionDeclaration declaration)
    {
        return held.TenantId == declaration.TenantId && held.PipelineId == declaration.PipelineId && held.Status != SubscriptionStatus.Archived
            && held.Schema == declaration.Schema && held.FilterKey == declaration.FilterKey && held.Context.Count == declaration.Context.Count
            && CopyContext(declaration.Context).All(entry => held.Context.TryGetValue(entry.Key, out string? value) && value == entry.Value);
    }

    private static Dictionary<string, string> CopyContext(IReadOnlyDictionary<string, string> context)
    {
        return JsonSerializer.Deserialize<Dictionary<string, string>>(JsonSerializer.Serialize(context, TestWireJson.Options))!;
    }

    private static string ItemId(
        PostModel post,
        DeliveryEventType type,
        string suffix)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{post.Id:N}:{post.Revision}:{JsonSerializer.SerializeToElement(type).GetString()}{suffix}"))).ToLowerInvariant();
    }

    private static bool IsSame(SubscriptionSelector left, SubscriptionSelector right)
    {
        return JsonElement.DeepEquals(JsonSerializer.SerializeToElement(left, TestWireJson.Options), JsonSerializer.SerializeToElement(right, TestWireJson.Options));
    }

    /// <summary>Returns the event as a pull reads it, its payload rendered for the subscription's schema.</summary>
    private static DeliveryEvent Rendered(Entry entry, DeliveryEvent item)
    {
        var data = Render(item.Data, entry.Subscription.Schema);
        if (data is { } payload && entry.MatchContexts.TryGetValue(item.EventId, out var context))
            data = WithContext(payload, context);

        return item with { Data = data };
    }

    private static JsonElement? Render(JsonElement? data, string? schema)
    {
        if (schema != PostEnvelopeConstants.EventSchema || data is not { } payload || !payload.TryGetProperty("base", out var envelope)
            || !envelope.TryGetProperty("extras", out var extras) || !extras.TryGetProperty("event", out var mapped) || mapped.ValueKind != JsonValueKind.Object) return data;

        return EventPayloadRules.Render(mapped, payload);
    }

    private static JsonElement WithContext(JsonElement payload, IReadOnlyDictionary<string, string> context)
    {
        if (payload.ValueKind != JsonValueKind.Object) return payload;

        var values = payload.EnumerateObject().Where(property => property.Name != "context").ToDictionary(property => property.Name, property => property.Value.Clone());
        values["context"] = JsonSerializer.SerializeToElement(context);
        return JsonSerializer.SerializeToElement(values);
    }

    /// <summary>Returns what a selector judges of a post revision: its envelope and links with publishers.</summary>
    internal static SelectorPostFacts Facts(PostModel post, IReadOnlyDictionary<Guid, Guid> publishers)
    {
        return new()
        {
            Envelope = post.Base,
            Links = [.. post.Links.Select(link => new SelectorLink(link.Id, link.ContentSourceId, publishers.GetValueOrDefault(link.ContentSourceId), link.Url))],
            PrimaryLinkId = post.FieldSources.TryGetValue("title", out var titleLink) ? titleLink : null,
        };
    }

    /// <summary>Reads the publisher of each source and the links of the posts each referenced pipeline found.</summary>
    /// <remarks>Runs under the post store's lock, where nothing can await.</remarks>
    internal static (
        IReadOnlyDictionary<Guid, Guid> ContentPublishers,
        IReadOnlyDictionary<Guid, SelectorSection> Sections
    ) ReadScope(
        IRegistrationBroker registry,
        FakePostBroker posts,
        IEnumerable<SubscriptionSelector> selectors,
        IReadOnlyCollection<PostModel> judged)
    {
        var publishers = registry.GetAllContentSourcesAsync().GetAwaiter().GetResult() is Result<IReadOnlyList<ContentSourceModel>>.Success { Value: var sources }
            ? sources.ToDictionary(source => source.Id, source => source.ContentPublisherId) : [];
        var sections = new Dictionary<Guid, SelectorSection>();
        foreach (var id in selectors.SelectMany(Refs).Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value).Distinct())
            if (registry.GetPipelineAsync(id).GetAwaiter().GetResult() is Result<PipelineModel>.Success { Value: var pipeline })
                sections[id] = new SelectorSection(pipeline.Id, judged.SelectMany(post => posts.LinkIds(post, pipeline)).ToHashSet());

        return (publishers, sections);
    }

    /// <summary>Returns the problem in a normalized selector that needs the registry, or null.</summary>
    internal static async Task<AppError?> FindUnknownReferenceAsync(
        IRegistrationBroker registry,
        SubscriptionSelector selector,
        CancellationToken ct)
    {
        var refs = Refs(selector).ToList();

        if (refs.Count == 0) return null;

        var publishers = await registry.GetAllContentPublishersAsync(ct) is Result<IReadOnlyList<ContentPublisherDto>>.Success { Value: var listed }
            ? listed.Select(publisher => publisher.Id).ToHashSet() : [];
        foreach (var id in refs.Where(reference => reference.ContentPublisherId.HasValue).Select(reference => reference.ContentPublisherId!.Value).Distinct())
            if (!publishers.Contains(id)) return SubscriptionErrors.ContentPublisherUnknown(id);
        foreach (var id in refs.Where(reference => reference.ContentSourceId.HasValue).Select(reference => reference.ContentSourceId!.Value).Distinct())
            if (await registry.GetContentSourceAsync(id, ct) is not Result<ContentSourceModel>.Success)
                return SubscriptionErrors.ContentSourceUnknown(id);
        foreach (var id in refs.Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value).Distinct())
            if (await registry.GetPipelineAsync(id, ct) is not Result<PipelineModel>.Success)
                return SubscriptionErrors.PipelineUnknown(id);

        return null;
    }

    private static IEnumerable<SelectorContentSourceRef> Refs(SubscriptionSelector selector)
    {
        return (selector.ContentSources?.Include ?? []).Concat(selector.ContentSources?.Exclude ?? []);
    }

    private static string Encode(Guid subscriptionId, int offset)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{subscriptionId:N}:{offset}"));
    }

    private static bool TryCursor(
        Guid subscriptionId,
        string? cursor,
        out int offset)
    {
        offset = 0;

        if (string.IsNullOrEmpty(cursor)) return true;
        if (cursor.Length > 256) return false;

        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split(':');
            return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out var id) && id == subscriptionId && int.TryParse(parts[1], out offset) && offset >= 0;
        }
        catch (FormatException) { return false; }
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }

    private sealed class Entry(SubscriptionModel subscription)
    {
        internal SubscriptionModel Subscription { get; set; } = subscription;
        internal List<DeliveryEvent> Events { get; } = [];
        internal Dictionary<Guid, IReadOnlyDictionary<string, string>> MatchContexts { get; } = [];
        internal DateTimeOffset? LastReadAtUtc { get; set; }
        internal int Read { get; set; }
    }
}
