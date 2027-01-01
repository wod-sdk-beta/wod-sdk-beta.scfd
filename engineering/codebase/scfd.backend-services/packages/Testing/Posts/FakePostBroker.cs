using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Validators;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Posts;

/// <summary>Implements the post contract in memory for consumer tests; no database or transport is involved.</summary>
public sealed class FakePostBroker(IRegistrationBroker registry, IUtcClock clock) : IPostBroker
{
    private readonly IValidator<SaveCaptureRequest> _captureValidator = Adapt(new SaveCaptureRequestValidator());
    private readonly IValidator<LinkObservation> _observationValidator = Adapt(new LinkObservationValidator(clock));
    private readonly IValidator<MergePostsRequest> _mergeValidator = Adapt(new MergePostsRequestValidator());
    private readonly IValidator<PostListPage> _listValidator = Adapt(new PostListPageValidator());
    private readonly Dictionary<Guid, PostModel> _posts = [];
    // When each gone post was found gone, as the module's state_since keeps it.
    private readonly Dictionary<Guid, DateTimeOffset> _goneSince = [];
    private readonly Dictionary<Guid, LinkEntry> _links = [];
    private readonly Dictionary<Guid, (PostMergeModel Merge, Guid[] Links)> _merges = [];
    private readonly HashSet<(Guid, Guid)> _keptApart = [];
    // What a post is matched by in each language it holds, as the module's post_texts keeps it.
    private readonly Dictionary<(Guid Post, string Language), (string Text, byte[] Numbers, Guid Link)> _texts = [];
    private readonly HashSet<(Guid Link, Guid Run)> _observed = [];
    private readonly Dictionary<Guid, (Guid ContentSource, Guid Pipeline, WorkType Type)> _runs = [];
    private readonly Dictionary<Guid, List<PostRevisionModel>> _revisions = [];
    internal object Gate { get; } = new();

    /// <summary>Raised by every write but a capture, with the post's status before it.</summary>
    internal event Action<PostModel, PostStatus, DeliveryEventType, Guid?, Guid?>? Updated;

    /// <summary>Raised by every capture with its event type, null when nothing changed, and who found the link.</summary>
    internal event Action<PostModel, PostStatus, DeliveryEventType?, IReadOnlyCollection<Guid>, Guid?, Guid?>? Captured;

    /// <summary>Registers a fake capture run so capture and observation calls can validate their run reference.</summary>
    public void RegisterRun(
        Guid runId,
        Guid contentSourceId,
        Guid pipelineId)
    {
        RegisterRun(runId, contentSourceId, pipelineId, WorkType.Capture);
    }

    /// <summary>Registers a fake run of a work type; a check or refresh run finds no known link for its pipeline.</summary>
    public void RegisterRun(
        Guid runId,
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        lock (Gate) _runs[runId] = (contentSourceId, pipelineId, type);
    }

    /// <inheritdoc />
    public async Task<Result<CaptureSaveResult>> SaveCaptureAsync(
        Guid contentSourceId,
        Guid? runId,
        Capture capture,
        PostEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_captureValidator.Check(new SaveCaptureRequest { ContentSourceId = contentSourceId, RunId = runId, Capture = capture, Envelope = envelope })
            is { } invalid)
            return Result<CaptureSaveResult>.Fail(invalid);
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success)
            return Result<CaptureSaveResult>.Fail(PostErrors.SourceNotFound());
        PipelineModel[] pipelines = await registry.GetAllPipelinesAsync(cancellationToken) is Result<IReadOnlyList<PipelineModel>>.Success { Value: var listed }
            ? [.. listed.Where(pipeline => pipeline.ContentSourceId == contentSourceId)] : [];
        var hasCheckSchedule = pipelines.Any(pipeline => pipeline.Schedules.Any(schedule => schedule.Type == WorkType.Check));

        lock (Gate)
        {
            if (!IsValidRun(runId, contentSourceId)) return Result<CaptureSaveResult>.Fail(PostErrors.CaptureRunForeign());

            var now = clock.UtcNow;
            capture = capture with { CapturedAtUtc = capture.CapturedAtUtc.ToMicroseconds() };
            var entry = _links.Values.SingleOrDefault(link => link.ContentSourceId == contentSourceId && link.Key == capture.ExternalKey);
            var isNew = entry is null;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(capture.ContentProjection)));
            var isNewPost = false;
            if (entry is null)
            {
                var candidates = _links.Values.Where(link => PostDuplicateRules.CanJoin(capture.RoleType) && PostDuplicateRules.CanJoin(link.RoleType)
                    && !_keptApart.Any(pair => pair.Item1 == link.PostId || pair.Item2 == link.PostId)
                    && (string.IsNullOrWhiteSpace(capture.OriginKey) || link.Origin is null || link.Origin == capture.OriginKey)
                    && (NormalizeUrl(link.Url) == NormalizeUrl(capture.Url) || (capture.OriginKey is not null && link.Origin == capture.OriginKey)
                        || HasSameReading(link, envelope,
                            isSameProjection: capture.ContentProjection.Length >= PostDuplicateRules.MinJoinTextLength && link.Hash == hash)))
                    .Select(link => link.PostId).Distinct().Take(2).ToArray();
                var postId = candidates.Length == 1 ? candidates[0] : Guid.CreateVersion7(now);
                isNewPost = !_posts.ContainsKey(postId);
                if (isNewPost)
                    _posts[postId] = new PostModel { Id = postId, Status = PostStatus.Live, Revision = 1,
                        Base = envelope, FirstSeenAtUtc = now, LastUpdatedAtUtc = now };
                entry = new LinkEntry { Id = Guid.CreateVersion7(now), PostId = postId, ContentSourceId = contentSourceId, Key = capture.ExternalKey,
                    Url = capture.Url, Status = LinkStatus.Live, StateSince = now, RoleType = capture.RoleType, Envelope = envelope, IsCheckable = hasCheckSchedule,
                    FirstSeen = now, FirstRun = runId };
                _links.Add(entry.Id, entry);
            }
            var foundBy = RecordFound(entry, isNew, runId, pipelines);
            var before = _posts[entry.PostId].Status;

            var isMissing = entry.Status is LinkStatus.Suspect or LinkStatus.Gone;
            var isOutdated = isMissing && capture.CapturedAtUtc <= entry.EvidenceAt;
            if (capture.CapturedAtUtc < entry.ReadAt || (isOutdated && capture.CapturedAtUtc == entry.ReadAt))
            {
                Captured?.Invoke(Read(entry.PostId), before, null, foundBy, runId, entry.Id);
                return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = Read(entry.PostId), LinkId = entry.Id, IsUpdated = false });
            }

            var changed = entry.Hash != hash;
            var restored = isMissing && !isOutdated;
            Guid? captureId = null;
            if (changed)
            {
                captureId = Guid.CreateVersion7(now); entry.CaptureId = captureId; entry.At = capture.CapturedAtUtc;
                entry.Hash = hash; entry.Envelope = envelope; entry.Origin = capture.OriginKey; entry.Url = capture.Url;
            }
            else RefreshEvidence(entry, envelope);
            if (restored) { entry.Status = entry.Status == LinkStatus.Gone ? LinkStatus.Relisted : LinkStatus.Live; entry.StateSince = now; }
            entry.ReadAt = capture.CapturedAtUtc;
            if (entry.LastSeen is null || entry.LastSeen < capture.CapturedAtUtc) entry.LastSeen = capture.CapturedAtUtc;
            if (!isOutdated)
            {
                entry.Missing = 0;
                if (entry.NextCheck is null || entry.NextCheck < capture.CapturedAtUtc.AddHours(6)) entry.NextCheck = capture.CapturedAtUtc.AddHours(6);
            }
            DeliveryEventType? written = !changed && !restored && !isNew ? null : isNewPost ? DeliveryEventType.PostNew : DeliveryEventType.PostChanged;
            if (written is not null) Resolve(entry.PostId, !isNewPost);
            Captured?.Invoke(Read(entry.PostId), before, written, foundBy, runId, entry.Id);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = Read(entry.PostId), LinkId = entry.Id, CaptureId = captureId, IsUpdated = changed, IsPostCreated = isNewPost });
        }
    }

    /// <inheritdoc />
    public async Task<Result<PostModel>> ObserveLinkAsync(
        Guid contentSourceId,
        LinkObservation observation,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_observationValidator.Check(observation) is { } invalid)
            return Result<PostModel>.Fail(invalid);

        var contentSourceResult = await registry.GetContentSourceAsync(contentSourceId, cancellationToken);

        lock (Gate)
        {
            var entry = _links.Values.SingleOrDefault(link => link.ContentSourceId == contentSourceId && link.Key == observation.ExternalKey);

            if (entry is null) return Result<PostModel>.Fail(PostErrors.LinkNotFound());
            if (!IsValidRun(runId, contentSourceId)) return Result<PostModel>.Fail(PostErrors.ObservationRunForeign());
            if (observation.SignalType != LinkSignalType.Present && (!entry.IsCheckable || contentSourceResult is not Result<ContentSourceModel>.Success { Value.Status: ContentSourceStatus.Active }))
                return Result<PostModel>.Ok(Read(entry.PostId));
            if (runId is { } run && !_observed.Add((entry.Id, run))) return Result<PostModel>.Ok(Read(entry.PostId));

            var now = clock.UtcNow;
            var newest = entry.EvidenceAt;
            var observedAt = observation.ObservedAtUtc is { } read ? read.ToMicroseconds() : newest > now ? newest.Value : now;
            var isNewer = observation.ObservedAtUtc is null || newest is null || observedAt > newest;
            var isSavedRead = observedAt == newest && observation.SignalType == LinkSignalType.Present && entry.Status is LinkStatus.Live or LinkStatus.Relisted;
            if (!isNewer && !isSavedRead) return Result<PostModel>.Ok(Read(entry.PostId));

            entry.CheckedAt = observedAt;
            entry.NextCheck = entry.CheckedAt.Value.AddHours(6);
            entry.CheckCount++;
            entry.OutcomeType = observation.SignalType;
            entry.CheckHttpStatus = observation.HttpStatus;
            entry.CheckRunId = runId;
            if (observation.SignalType == LinkSignalType.Present) entry.LastSeen = entry.CheckedAt;
            entry.Missing = observation.SignalType == LinkSignalType.Present ? 0 : entry.Missing + 1;
            var next = observation.SignalType switch
            {
                _ when !isNewer => entry.Status,
                LinkSignalType.Present when entry.Status == LinkStatus.Gone => LinkStatus.Relisted,
                LinkSignalType.Present => LinkStatus.Live,
                LinkSignalType.StrongNegative when observation.Reason is "direct_410" or "compliance_delete" or "delete_update" => LinkStatus.Gone,
                LinkSignalType.StrongNegative when entry.Missing >= 2 => LinkStatus.Gone,
                _ when entry.Status == LinkStatus.Gone => LinkStatus.Gone,
                _ => LinkStatus.Suspect,
            };
            if (entry.Status != next)
            {
                var before = _posts[entry.PostId].Status;
                entry.Status = next; entry.StateSince = clock.UtcNow; Resolve(entry.PostId, true);
                Updated?.Invoke(Read(entry.PostId), before, DeliveryEventType.LinkState, runId, entry.Id);
            }

            return Result<PostModel>.Ok(Read(entry.PostId));
        }
    }

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (Gate) return Task.FromResult(_posts.ContainsKey(postId)
            ? Result<PostModel>.Ok(Read(postId)) : Result<PostModel>.Fail(PostErrors.NotFound()));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostModel>>> GetAllPostsAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        if (_listValidator.Check(new PostListPage(limit)) is { } invalid) return Result<IReadOnlyList<PostModel>>.Fail(invalid);

        lock (Gate) return Result<IReadOnlyList<PostModel>>.Ok(Snapshot().Where(post => post.MergedInto is null)
            .OrderByDescending(post => post.LastUpdatedAtUtc).ThenByDescending(post => post.Id).Take(limit).ToArray());
    }

    /// <inheritdoc />
    public Task<Result<PostMergeModel>> MergeAsync(
        Guid survivorId,
        Guid loserId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (Gate)
        {
            if (_mergeValidator.Check(new MergePostsRequest { SurvivorId = survivorId, LoserId = loserId }) is { } invalid)
                return Task.FromResult(Result<PostMergeModel>.Fail(invalid));
            if (!_posts.TryGetValue(survivorId, out var survivor) || !_posts.TryGetValue(loserId, out var loser))
                return Task.FromResult(Result<PostMergeModel>.Fail(PostErrors.MergePostsNotFound()));
            if (survivor.MergedInto is not null || loser.MergedInto is not null)
                return Task.FromResult(Result<PostMergeModel>.Fail(PostErrors.MergePostMerged()));
            if (_merges.Values.Any(value => !value.Merge.IsUndone
                    && (value.Merge.SurvivorId == survivorId || value.Merge.LoserId == survivorId || value.Merge.SurvivorId == loserId || value.Merge.LoserId == loserId)))
                return Task.FromResult(Result<PostMergeModel>.Fail(PostErrors.MergeOpen()));

            var ids = _links.Values.Where(link => link.PostId == loserId).Select(link => link.Id).ToArray();
            foreach (var id in ids) _links[id].PostId = survivorId;
            _keptApart.Remove(Pair(survivorId, loserId));
            _posts[loserId] = loser with { MergedInto = survivorId, Revision = loser.Revision + 1, LastUpdatedAtUtc = clock.UtcNow };
            Record(loserId, loser.Base);
            Resolve(survivorId, true);
            var merge = new PostMergeModel { Id = Guid.CreateVersion7(clock.UtcNow), SurvivorId = survivorId, LoserId = loserId, IsUndone = false };
            _merges.Add(merge.Id, (merge, ids));
            Updated?.Invoke(Read(loserId), loser.Status, DeliveryEventType.PostMerged, null, null);
            Updated?.Invoke(Read(survivorId), survivor.Status, DeliveryEventType.PostChanged, null, null);
            return Task.FromResult(Result<PostMergeModel>.Ok(merge));
        }
    }

    /// <inheritdoc />
    public Task<Result<PostMergeModel>> UnmergeAsync(Guid mergeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (Gate)
        {
            if (!_merges.TryGetValue(mergeId, out var state)) return Task.FromResult(Result<PostMergeModel>.Fail(PostErrors.MergeNotFound()));
            if (state.Merge.IsUndone) return Task.FromResult(Result<PostMergeModel>.Ok(state.Merge));

            foreach (var id in state.Links) _links[id].PostId = state.Merge.LoserId;
            _posts[state.Merge.LoserId] = _posts[state.Merge.LoserId] with { MergedInto = null };
            _keptApart.Add(Pair(state.Merge.SurvivorId, state.Merge.LoserId));
            var survivorBefore = _posts[state.Merge.SurvivorId].Status;
            Resolve(state.Merge.SurvivorId, true); Resolve(state.Merge.LoserId, true);
            var undone = state.Merge with { IsUndone = true }; _merges[mergeId] = (undone, state.Links);
            Updated?.Invoke(Read(undone.SurvivorId), survivorBefore, DeliveryEventType.PostUnmerged, null, null);
            // A merged post was out of sight, so it returns as a gone one does.
            Updated?.Invoke(Read(undone.LoserId), PostStatus.Gone, DeliveryEventType.PostUnmerged, null, null);
            return Task.FromResult(Result<PostMergeModel>.Ok(undone));
        }
    }

    /// <summary>Stores an answer's tags on the post as its next revision, as the module's tag pass does.</summary>
    internal void WriteTags(Guid postId, IReadOnlyList<PostTag> tags)
    {
        lock (Gate)
        {
            foreach (var link in _links.Values.Where(link => link.PostId == postId)) link.Envelope = link.Envelope with { Tags = tags };
            var before = _posts[postId].Status;
            Resolve(postId, true);
            Updated?.Invoke(Read(postId), before, DeliveryEventType.PostChanged, null, null);
        }
    }

    /// <summary>Returns the links of a post that a pipeline found, or owns because they were only imported.</summary>
    internal IEnumerable<Guid> LinkIds(PostModel post, PipelineModel pipeline)
    {
        return post.Links.Select(link => link.Id)
            .Where(id => _links.TryGetValue(id, out var link)
                && (link.FoundBy.Contains(pipeline.Id) || (link.IsImported && link.ContentSourceId == pipeline.ContentSourceId)));
    }

    /// <summary>Records the pipelines a capture of the link counts for and returns those that are new to it.</summary>
    /// <remarks>An import, a capture without a run, counts for the whole source until a run finds the link.</remarks>
    private Guid[] RecordFound(
        LinkEntry entry,
        bool isNewLink,
        Guid? runId,
        IReadOnlyList<PipelineModel> pipelines)
    {
        // An imported link already belongs to the pipelines declared since.
        if (entry.IsImported) entry.FoundBy.UnionWith(pipelines.Select(pipeline => pipeline.Id));

        Guid[] found = runId is { } id
            // A run of any type finds the link its capture brought.
            ? !isNewLink && _runs[id].Type is WorkType.Check or WorkType.Refresh or WorkType.Metrics or WorkType.PostContentProcessing
                ? [] : [_runs[id].Pipeline]
            : entry.FoundBy.Count > 0 && !entry.IsImported ? [] : [.. pipelines.Select(pipeline => pipeline.Id)];
        if (entry.FoundBy.Count == 0 && found is [var only])
            entry.FoundFirstBy = only;
        entry.IsImported = runId is null ? entry.IsImported || entry.FoundBy.Count == 0 : entry.IsImported && found.Length == 0;

        return [.. found.Order().Where(entry.FoundBy.Add)];
    }

    /// <summary>Gets the links with when each was first seen and the run of its first capture.</summary>
    internal IReadOnlyList<LinkView> Links()
    {
        return [.. _links.Values
            .Select(link => new LinkView(link.Id, link.PostId, link.ContentSourceId, link.Url, link.FirstSeen, link.FirstRun, link.FoundFirstBy,
                link.Status == LinkStatus.Gone ? link.StateSince : null))];
    }

    /// <summary>Gets when a post was found gone; null while it is not gone.</summary>
    internal DateTimeOffset? GoneSince(Guid postId)
    {
        lock (Gate) return _goneSince.TryGetValue(postId, out var since) ? since : null;
    }

    /// <summary>Gets a post as stored, or null when the fake holds none.</summary>
    internal PostModel? Find(Guid postId)
    {
        return _posts.TryGetValue(postId, out var post) ? post : null;
    }

    /// <summary>Gets a post's recorded revisions, oldest first.</summary>
    internal IReadOnlyList<PostRevisionModel> Revisions(Guid postId)
    {
        return _revisions.TryGetValue(postId, out var list) ? [.. list] : [];
    }

    internal IReadOnlyList<PostModel> Snapshot()
    {
        return _posts.Values.Select(post => Read(post.Id)).ToArray();
    }

    internal Guid? PipelineFor(Guid? runId)
    {
        return runId is { } id && _runs.TryGetValue(id, out var run) ? run.Pipeline : null;
    }

    private PostModel Read(Guid id)
    {
        return _posts[id] with { Links = _links.Values.Where(link => link.PostId == id).Select(link => new PostLinkModel
        {
            Id = link.Id, ContentSourceId = link.ContentSourceId, ExternalKey = link.Key, Url = link.Url, Status = link.Status, RoleType = link.RoleType, CaptureId = link.CaptureId, CapturedAtUtc = link.At,
            LastCheckedAtUtc = link.CheckedAt, LastSeenAtUtc = link.LastSeen, NextCheckEligibleAtUtc = link.NextCheck,
            LastCheckOutcomeType = link.OutcomeType, LastCheckHttpStatus = link.CheckHttpStatus,
            LastCheckRunId = link.CheckRunId, CheckCount = link.CheckCount,
            LastCheckRunType = link.CheckRunId is { } checkedBy && _runs.TryGetValue(checkedBy, out var run) ? run.Type : null,
            SourceFields = link.Envelope.Extras.TryGetValue("source", out var native) ? native : null,
        }).ToArray() };
    }

    /// <summary>Records the post's revision: <c>created</c> when new, else its changed top-level base fields.</summary>
    private void Record(Guid postId, PostEnvelope? before)
    {
        var post = _posts[postId];
        if (!_revisions.TryGetValue(postId, out var list))
            _revisions[postId] = list = [];

        if (list.Any(revision => revision.Revision == post.Revision))
            return;

        list.Add(new PostRevisionModel
        {
            Revision = post.Revision, At = clock.UtcNow,
            UpdatedFields = before is null ? [PostRevisionConstants.Created] : UpdatedFields(before, post.Base),
        });
    }

    private static string[] UpdatedFields(PostEnvelope before, PostEnvelope after)
    {
        var previous = JsonSerializer.SerializeToElement(before, TestWireJson.Options);
        var next = JsonSerializer.SerializeToElement(after, TestWireJson.Options);
        var names = previous.EnumerateObject().Select(field => field.Name).Union(next.EnumerateObject().Select(field => field.Name));
        return [.. names.Where(name => !PostRevisionConstants.IgnoredFields.Contains(name))
            .Where(name => !JsonElement.DeepEquals(Field(previous, name), Field(next, name)))
            .Order(StringComparer.Ordinal)];
    }

    private static JsonElement Field(JsonElement value, string name)
    {
        return value.TryGetProperty(name, out var field) ? field : JsonSerializer.SerializeToElement<object?>(null);
    }

    private void Resolve(Guid postId, bool bump)
    {
        var before = _posts[postId].Base;
        var rows = Ranked(postId);

        if (rows.Length == 0) return;

        var fields = new Dictionary<string, JsonElement>(); var provenance = new Dictionary<string, Guid>(); var extractionSources = new Dictionary<string, FieldSource>();
        foreach (var row in rows)
            foreach (var field in JsonSerializer.SerializeToElement(row.Envelope, TestWireJson.Options).EnumerateObject())
            {
                if (field.Name == "fieldSources" || fields.ContainsKey(field.Name) || field.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                    || (field.Value.ValueKind == JsonValueKind.Array && field.Value.GetArrayLength() == 0)
                    || (field.Value.ValueKind == JsonValueKind.Object && !field.Value.EnumerateObject().Any())) continue;

                fields.Add(field.Name, field.Value.Clone());
                if (field.Name is not "schema" and not "extraction" and not "fieldSources") provenance.Add(field.Name, row.Id);
                if (row.Envelope.FieldSources.TryGetValue(field.Name, out var extractionSource)) extractionSources[field.Name] = extractionSource;
            }
        fields["fieldSources"] = JsonSerializer.SerializeToElement(extractionSources, TestWireJson.Options);
        var checkable = rows.Where(row => row.IsCheckable).ToArray();
        _posts[postId] = _posts[postId] with
        {
            Base = JsonSerializer.Deserialize<PostEnvelope>(JsonSerializer.Serialize(fields), TestWireJson.Options)!, FieldSources = provenance,
            Revision = _posts[postId].Revision + (bump ? 1 : 0), LastUpdatedAtUtc = clock.UtcNow,
            Status = checkable.Length == 0 || checkable.Any(row => row.Status is LinkStatus.Live or LinkStatus.Relisted) ? PostStatus.Live
                : checkable.Any(row => row.Status == LinkStatus.Suspect) ? PostStatus.Suspect : PostStatus.Gone,
        };
        if (_posts[postId].Status == PostStatus.Gone)
            _goneSince.TryAdd(postId, clock.UtcNow);
        else
            _goneSince.Remove(postId);
        Record(postId, bump ? before : null);
        RecordText(postId, rows[0].Id);
    }

    /// <summary>Records the text the post is matched by, and drops one in a language its link has left.</summary>
    private void RecordText(Guid postId, Guid linkId)
    {
        var post = _posts[postId].Base;
        var language = LanguageOf(post);

        foreach (var (key, row) in _texts.Where(text => text.Key.Post == postId && text.Key.Language != language).ToArray())
            if (!(_links.TryGetValue(row.Link, out var writer) && writer.PostId == postId && LanguageOf(writer.Envelope) == key.Language))
                _texts.Remove(key);

        _texts[(postId, language)] = (PostDuplicateRules.NormalizeText(post), PostDuplicateRules.NumberSignature(post, TestWireJson.Options), linkId);
    }

    /// <summary>Takes an unchanged reading's source warnings and media; the post keeps its revision.</summary>
    private void RefreshEvidence(LinkEntry entry, PostEnvelope envelope)
    {
        entry.Envelope = entry.Envelope with { Flags = [.. envelope.Flags.Where(IsSourceWarning), .. entry.Envelope.Flags.Where(flag => !IsSourceWarning(flag))] };

        if (envelope.Media.Count == 0) return;

        entry.Envelope = entry.Envelope with { Media = envelope.Media };
        var post = _posts[entry.PostId];

        if (post.FieldSources.TryGetValue("media", out var provider))
        {
            if (provider == entry.Id) _posts[entry.PostId] = post with { Base = post.Base with { Media = envelope.Media } };
        }
        else if (post.Base.Media.Count == 0)
        {
            var best = Ranked(entry.PostId).First(row => row.Envelope.Media.Count > 0);
            _posts[entry.PostId] = post with
            {
                Base = post.Base with { Media = best.Envelope.Media },
                FieldSources = new Dictionary<string, Guid>(post.FieldSources) { ["media"] = best.Id },
            };
        }
    }

    /// <summary>Tells whether a reading repeats a link's post, by its projection or by its text.</summary>
    private bool HasSameReading(
        LinkEntry link,
        PostEnvelope envelope,
        bool isSameProjection)
    {
        if (_posts[link.PostId].Base.Type != envelope.Type || !PostDuplicateRules.HasSameContacts(link.Envelope, envelope))
            return false;

        var text = PostDuplicateRules.NormalizeText(envelope);
        var numbers = PostDuplicateRules.NumberSignature(envelope, TestWireJson.Options);

        return _texts.Any(row => row.Key.Post == link.PostId && row.Value.Numbers.AsSpan().SequenceEqual(numbers)
            && (isSameProjection || (text.Length >= PostDuplicateRules.MinJoinTextLength && row.Value.Text == text)));
    }

    /// <summary>Lists a post's links in the order their readings resolve it: live first, then newest.</summary>
    private LinkEntry[] Ranked(Guid postId)
    {
        return [.. _links.Values.Where(link => link.PostId == postId)
            .OrderBy(link => link.Status is LinkStatus.Live or LinkStatus.Relisted ? 0 : 1).ThenByDescending(link => link.At).ThenBy(link => link.Id)];
    }

    private static bool IsSourceWarning(string flag)
    {
        return flag.StartsWith("source_warning:", StringComparison.Ordinal);
    }

    private static string NormalizeUrl(string value)
    {
        return new UriBuilder(value) { Fragment = string.Empty }.Uri.AbsoluteUri;
    }

    private static string LanguageOf(PostEnvelope envelope)
    {
        return envelope.Language?.Code ?? "und";
    }

    private static (Guid, Guid) Pair(Guid first, Guid second)
    {
        return first.CompareTo(second) < 0 ? (first, second) : (second, first);
    }

    private bool IsValidRun(Guid? runId, Guid contentSourceId)
    {
        return runId is null || _runs.TryGetValue(runId.Value, out var run) && run.ContentSource == contentSourceId;
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }

    private sealed class LinkEntry
    {
        internal required Guid Id, ContentSourceId;
        internal Guid PostId;
        internal required string Key, Url;
        internal string? Hash, Origin;
        internal required PostEnvelope Envelope;
        internal int Missing;
        internal bool IsCheckable;
        internal LinkStatus Status;
        internal LinkRoleType RoleType;
        internal Guid? CaptureId;
        internal DateTimeOffset? At, ReadAt;
        internal DateTimeOffset? CheckedAt, LastSeen, NextCheck;
        internal DateTimeOffset? EvidenceAt => LastSeen is null || CheckedAt > LastSeen ? CheckedAt : LastSeen;
        internal LinkSignalType? OutcomeType;
        internal int CheckCount;
        internal int? CheckHttpStatus;
        internal Guid? CheckRunId;
        internal DateTimeOffset StateSince;
        internal DateTimeOffset FirstSeen;
        internal Guid? FirstRun;
        internal HashSet<Guid> FoundBy { get; } = [];
        internal Guid? FoundFirstBy;
        internal bool IsImported;
    }

    /// <summary>Represents a link as the fake overview reads it.</summary>
    internal sealed record LinkView(
        Guid Id,
        Guid PostId,
        Guid ContentSourceId,
        string Url,
        DateTimeOffset FirstSeen,
        Guid? FirstRun,
        Guid? FoundFirstBy,
        DateTimeOffset? GoneAt = null);
}
