using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Serves pull subscriptions over a durable cursor: pipeline channels and tag selectors.</summary>
internal sealed partial class ModuleDeliveryBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock,
    IEnumerable<IDeliveryPostFilter> filters,
    IEnumerable<ISelectorUpdateHook> hooks,
    ListingFieldMaps listingMaps,
    ApplicationDeadlineMappers deadlineMappers,
    IValidator<SubscriptionDeclaration> declarationValidator,
    IValidator<SelectorUpdate> updateValidator,
    IValidator<SubscriptionStateUpdate> stateValidator,
    IValidator<DeliveryEventPage> pageValidator,
    ILogger<ModuleDeliveryBroker> logger) : IDeliveryBroker
{
    private readonly DeliveryPostFilters postFilters = new(filters, logger, clock);

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default)
    {
        if (declaration is null) return Result<SubscriptionModel>.Fail(SubscriptionErrors.DeclarationRequired());
        if (declarationValidator.Check(declaration) is { } invalid) return Result<SubscriptionModel>.Fail(invalid);
        if (declaration.Selector is not null) return await SubscribeSelectorAsync(declaration, cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await ChannelRefusalAsync(connection, null, declaration, cancellationToken) is { } early) return early;

        // As for a selector change: the pool is judged before the posts lock, and under it only what moved meanwhile.
        var judge = new ChannelJudge(connection, listingMaps, postFilters, declaration);
        if (declaration.BackfillModeType != BackfillModeType.None)
        {
            await PostgresBackfillRepository.CreateAsync(connection, cancellationToken);
            await judge.JudgeAsync(null, cancellationToken);
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);

        // The posts lock is held, so of two equal requests sent at once the second finds the first one's row.
        if (await ChannelRefusalAsync(connection, transaction, declaration, cancellationToken) is { } refusal) return refusal;

        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        await PostgresSubscriptionRepository.InsertChannelAsync(connection, transaction, id, declaration, now, cancellationToken);
        if (declaration.BackfillModeType != BackfillModeType.None)
            await PostgresBackfillRepository.AppendRangeAsync(connection, transaction, id, await judge.JudgeAsync(transaction, cancellationToken), now, cancellationToken);

        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, id, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<SubscriptionModel>.Ok(model);
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadAsync(connection, null, subscriptionId, cancellationToken);

        return subscription is null ? Result<SubscriptionModel>.Fail(SubscriptionErrors.NotFound()) : Result<SubscriptionModel>.Ok(subscription);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubscriptionModel>>> ListSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return Result<IReadOnlyList<SubscriptionModel>>.Ok(await PostgresSubscriptionRepository.ListAsync(connection, tenantId, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<DeliveryEvent>>> PullAsync(Guid subscriptionId, string? cursor = null, int limit = 100, CancellationToken cancellationToken = default)
    {
        if (pageValidator.Check(new DeliveryEventPage(limit)) is { } invalid) return Result<CursorPage<DeliveryEvent>>.Fail(invalid);
        if (!TryCursor(subscriptionId, cursor, out var transactionId, out var rowId))
            return Result<CursorPage<DeliveryEvent>>.Fail(SubscriptionErrorTexts.CursorInvalid.ToFieldError("Cursor"));

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadAsync(connection, null, subscriptionId, cancellationToken);

        if (subscription is null) return Result<CursorPage<DeliveryEvent>>.Fail(SubscriptionErrors.NotFound());

        var rows = new List<(ulong TransactionId, long Id, DeliveryEvent Event)>();
        foreach (var row in await PostgresSubscriptionRepository.ReadEventsAsync(connection, subscriptionId, transactionId, rowId, limit + 1, cancellationToken))
        {
            var matched = row.Matched;
            var data = row.Payload is { } stored ? RenderPayload(stored, subscription.Schema, deadlineMappers) : (JsonElement?)null;
            if (data is { } payload && matched?.Context is { } matchedContext)
                data = WithContext(payload, matchedContext);
            rows.Add((row.TransactionId, row.Id, new DeliveryEvent
            {
                EventId = row.EventId, ItemId = row.ItemId, SubscriptionId = subscriptionId, PipelineId = subscription.PipelineId, Type = DeliveryEventTypeExtensions.Parse(row.Type),
                OccurredAtUtc = row.OccurredAt, PostId = row.PostId, Revision = row.Revision, LinkId = row.LinkId,
                RunId = row.RunId, Reason = row.Reason,
                Data = data, Context = subscription.Context,
                Match = matched is null ? null : new SubscriptionMatch { SelectorVersion = matched.SelectorVersion, VerdictType = matched.VerdictType, Clauses = matched.Clauses },
            }));
        }
        var hasMore = rows.Count > limit;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        if (subscription.Schema == PostEnvelopeConstants.EventSchema
            && await DeliveryMediaFiles.ReadAsync(connection, subscriptionId, rows.Select(row => row.Event), cancellationToken) is { Count: > 0 } copies)
            for (var index = 0; index < rows.Count; index++)
                if (rows[index].Event is { PostId: { } postId, Data: { } payload } delivered && DeliveryMediaFiles.Apply(payload, postId, copies) is { } filled)
                    rows[index] = (rows[index].TransactionId, rows[index].Id, delivered with { Data = filled });
        var next = rows.Count == 0 ? cursor ?? EncodeCursor(subscriptionId, transactionId, rowId)
            : EncodeCursor(subscriptionId, rows[^1].TransactionId, rows[^1].Id);
        return Result<CursorPage<DeliveryEvent>>.Ok(new CursorPage<DeliveryEvent> { Data = rows.Select(row => row.Event).ToArray(), Next = next, HasMore = hasMore });
    }

    /// <inheritdoc />
    public async Task<Result<SelectorUpdateModel>> SetSelectorAsync(Guid subscriptionId, SelectorUpdate update, CancellationToken cancellationToken = default)
    {
        if (update is null) return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.SelectorRequired());

        var window = update.WindowSinceUtc?.ToUniversalTime() ?? clock.UtcNow.AddDays(-SelectorRules.DefaultWindowDays);
        var written = await WriteSelectorAsync(subscriptionId, update, window, cancellationToken);
        // After the write gave its connection back: the hooks open connections of their own.
        if (written is Result<SelectorUpdateModel>.Success { Value.IsUpdated: true })
            await RunHooksAsync(subscriptionId, window, cancellationToken);

        return written;
    }

    /// <summary>Stores a selector change and the events it causes in the window, in one transaction.</summary>
    private async Task<Result<SelectorUpdateModel>> WriteSelectorAsync(Guid subscriptionId, SelectorUpdate update, DateTimeOffset window,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var known = await ReadUpdatableAsync(connection, null, subscriptionId, cancellationToken);

        if (known is not Result<SelectorSubscriptionModel>.Success { Value: var stored }) return Refused(known);
        if (updateValidator.Check(update) is { } invalid) return Result<SelectorUpdateModel>.Fail(invalid);

        var selector = SelectorRules.Normalize(update.Selector);

        if (await PostgresSelectorRepository.FindUnknownReferenceAsync(connection, null, selector, cancellationToken) is { } unknown)
            return Result<SelectorUpdateModel>.Fail(unknown);

        var json = StoreJson.Write(selector);
        var judge = new SelectorJudge(connection, listingMaps, selector, stored.Schema, stored.Context, isPreparing: false);
        IReadOnlyList<SelectorUpdateWrite>? followers = null;

        // The posts lock stops every post write, so the reading and judging run before it and only what moved runs again.
        if (!await PostgresSubscriptionRepository.IsSelectorStoredAsync(connection, null, subscriptionId, json, cancellationToken))
        {
            var early = await PostgresSelectorRepository.ReadWindowAsync(connection, null, subscriptionId, window, SelectorRules.MaxWindowPosts + 1, cancellationToken);

            if (IsWindowTooLarge(early)) return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.WindowTooLarge());

            await judge.JudgeAsync(null, early, cancellationToken);
            followers = await PrepareHooksAsync(connection, subscriptionId, selector, window, cancellationToken);
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.LockPostsAsync(transaction, cancellationToken);
        var locked = await ReadUpdatableAsync(connection, transaction, subscriptionId, cancellationToken);

        if (locked is not Result<SelectorSubscriptionModel>.Success { Value: { Version: { } version } }) return Refused(locked);
        if (await PostgresSubscriptionRepository.IsSelectorStoredAsync(connection, transaction, subscriptionId, json, cancellationToken))
            return Result<SelectorUpdateModel>.Ok(new SelectorUpdateModel { Subscription = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, subscriptionId, cancellationToken))!, IsUpdated = false });

        var candidates = await PostgresSelectorRepository.ReadWindowAsync(connection, transaction, subscriptionId, window,
            SelectorRules.MaxWindowPosts + 1, cancellationToken);

        if (IsWindowTooLarge(candidates)) return Result<SelectorUpdateModel>.Fail(SubscriptionErrors.WindowTooLarge());

        await judge.JudgeAsync(transaction, candidates, cancellationToken);
        var now = clock.UtcNow;
        var next = version + 1;
        await PostgresSubscriptionRepository.UpdateSelectorAsync(connection, transaction, subscriptionId, json, next, cancellationToken);
        int considered = 0, pending = 0;
        var outcomes = new List<SelectorOutcome>();
        foreach (var candidate in candidates)
        {
            if (judge.Find(candidate.PostId) is not { } verdict) continue;

            considered++;
            if (verdict == SelectorVerdictType.Pending) pending++;
            else if (!candidate.WasSeen && verdict == SelectorVerdictType.Match) outcomes.Add(new(candidate.PostId, DeliveryEventType.PostNew, "backfill"));
            else if (candidate is { WasSeen: true, IsUnmatched: false } && verdict == SelectorVerdictType.NoMatch) outcomes.Add(new(candidate.PostId, DeliveryEventType.PostUnmatched, "resync"));
            else if (candidate is { WasSeen: true, IsUnmatched: true } && verdict == SelectorVerdictType.Match) outcomes.Add(new(candidate.PostId, DeliveryEventType.PostChanged, "resync"));
        }
        var written = await judge.AppendRangeAsync(transaction, subscriptionId, next, outcomes, now, cancellationToken);
        var (newMatches, unmatched, rematched) = (written.GetValueOrDefault(DeliveryEventType.PostNew),
            written.GetValueOrDefault(DeliveryEventType.PostUnmatched), written.GetValueOrDefault(DeliveryEventType.PostChanged));
        await PostgresSubscriptionRepository.InsertSelectorVersionAsync(connection, transaction, subscriptionId, next, json, window, (considered, newMatches, unmatched, rematched, pending), update.UpdatedBy, now, cancellationToken);
        // Another change stored this selector before the first read and took it back since: the hooks read under the lock.
        foreach (var write in followers ?? await PrepareHooksAsync(connection, subscriptionId, selector, window, cancellationToken))
            await write(transaction, cancellationToken);
        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, subscriptionId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<SelectorUpdateModel>.Ok(new SelectorUpdateModel
        {
            Subscription = model, IsUpdated = true, WindowSinceUtc = window, Considered = considered, NewMatches = newMatches,
            Unmatched = unmatched, Rematched = rematched, Pending = pending,
        });
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> SetStateAsync(Guid subscriptionId, SubscriptionStatus state, CancellationToken cancellationToken = default)
    {
        if (stateValidator.Check(new SubscriptionStateUpdate { Status = state }) is { } invalid) return Result<SubscriptionModel>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.LockPostsAsync(transaction, cancellationToken);

        if (await PostgresSubscriptionRepository.ReadStateAsync(connection, transaction, subscriptionId, cancellationToken) is not { } current)
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.NotFound());

        var wanted = state.ToString().ToLowerInvariant();
        if (current != wanted)
        {
            if (current == "archived") return Result<SubscriptionModel>.Fail(SubscriptionErrors.ArchivedIsFinal());

            await PostgresSubscriptionRepository.UpdateStateAsync(connection, transaction, subscriptionId, wanted, cancellationToken);
        }
        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, subscriptionId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<SubscriptionModel>.Ok(model);
    }

    /// <summary>Subscribes a tenant to a selector over the pool and backfills the posts it matches.</summary>
    private async Task<Result<SubscriptionModel>> SubscribeSelectorAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken)
    {
        var selector = SelectorRules.Normalize(declaration.Selector!);
        var since = declaration.BackfillModeType == BackfillModeType.Since ? declaration.BackfillSinceUtc?.ToUniversalTime() : null;
        var stored = await InsertSelectorAsync(declaration, selector, since, cancellationToken);
        // After the insert gave its connection back: the hooks open connections of their own.
        if (stored is Result<SubscriptionModel>.Success { Value: var added })
            await RunHooksAsync(added.Id, since, cancellationToken);

        return stored;
    }

    /// <summary>Stores a selector subscription with its first version and backfill, in one transaction.</summary>
    private async Task<Result<SubscriptionModel>> InsertSelectorAsync(SubscriptionDeclaration declaration, SubscriptionSelector selector,
        DateTimeOffset? since, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await SelectorRefusalAsync(connection, null, declaration, selector, cancellationToken) is { } early) return early;

        // As for a selector change: the pool is judged before the posts lock, and under it only what moved meanwhile.
        var judge = new SelectorJudge(connection, listingMaps, selector, declaration.Schema, declaration.Context, isPreparing: true);
        if (declaration.BackfillModeType != BackfillModeType.None)
        {
            await PostgresBackfillRepository.CreateAsync(connection, cancellationToken);
            await judge.JudgeAsync(null, await PostgresSubscriptionRepository.ReadSelectorCandidatesAsync(connection, null, since, cancellationToken), cancellationToken);
        }

        var followers = await PrepareHooksAsync(connection, null, selector, since, cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);

        if (await SelectorRefusalAsync(connection, transaction, declaration, selector, cancellationToken) is { } refusal) return refusal;

        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        var json = StoreJson.Write(selector);

        try
        {
            await PostgresSubscriptionRepository.InsertSelectorAsync(connection, transaction, id, declaration, since, json, now, cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.NameTaken(declaration.Name!));
        }

        int considered = 0, newMatches = 0, pending = 0;

        if (declaration.BackfillModeType != BackfillModeType.None)
        {
            var candidates = await PostgresSubscriptionRepository.ReadSelectorCandidatesAsync(connection, transaction, since, cancellationToken);
            await judge.JudgeAsync(transaction, candidates, cancellationToken);
            var verdicts = candidates.Select(candidate => (candidate.PostId, Verdict: judge.Find(candidate.PostId))).Where(judged => judged.Verdict is not null).ToList();
            var matches = verdicts.Where(judged => judged.Verdict == SelectorVerdictType.Match).Select(judged => judged.PostId).ToList();
            considered = verdicts.Count;
            pending = verdicts.Count(judged => judged.Verdict == SelectorVerdictType.Pending);
            newMatches = await PostgresBackfillRepository.AppendRangeAsync(connection, transaction, id, matches, now, cancellationToken);
        }
        await PostgresSubscriptionRepository.InsertSelectorVersionAsync(connection, transaction, id, 1, json, since, (considered, newMatches, 0, 0, pending), null, now, cancellationToken);
        foreach (var write in followers)
            await write(transaction, cancellationToken);

        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, id, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<SubscriptionModel>.Ok(model);
    }

    /// <summary>Returns why a channel declaration is refused by what is stored, or null.</summary>
    private static async Task<Result<SubscriptionModel>?> ChannelRefusalAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        SubscriptionDeclaration declaration, CancellationToken cancellationToken)
    {
        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, declaration.TenantId, cancellationToken))
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.TenantInactive());
        if (await PostgresSubscriptionRepository.ReadPipelineSectionAsync(connection, transaction, declaration.PipelineId!.Value, cancellationToken) is null)
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.PipelineNotFound());

        return !await PostgresSubscriptionRepository.IsChannelTakenAsync(connection, transaction, declaration, cancellationToken) ? null
            : Result<SubscriptionModel>.Fail(SubscriptionErrors.ChannelTaken());
    }

    /// <summary>Returns why a selector declaration is refused by what is stored, or null.</summary>
    private static async Task<Result<SubscriptionModel>?> SelectorRefusalAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        SubscriptionDeclaration declaration, SubscriptionSelector selector, CancellationToken cancellationToken)
    {
        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, declaration.TenantId, cancellationToken))
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.TenantInactive());
        if (await PostgresSubscriptionRepository.IsNameTakenAsync(connection, transaction, declaration.TenantId, declaration.Name, cancellationToken))
            return Result<SubscriptionModel>.Fail(SubscriptionErrors.NameTaken(declaration.Name!));

        return await PostgresSelectorRepository.FindUnknownReferenceAsync(connection, transaction, selector, cancellationToken) is { } unknown
            ? Result<SubscriptionModel>.Fail(unknown) : null;
    }

    /// <summary>Reads the subscription whose selector may change, or why it may not.</summary>
    private static async Task<Result<SelectorSubscriptionModel>> ReadUpdatableAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid subscriptionId, CancellationToken cancellationToken)
    {
        if (await PostgresSubscriptionRepository.ReadRowAsync(connection, transaction, subscriptionId, cancellationToken) is not { } stored)
            return Result<SelectorSubscriptionModel>.Fail(SubscriptionErrors.NotFound());
        if (stored.Type != "selector" || stored.Version is null)
            return Result<SelectorSubscriptionModel>.Fail(SubscriptionErrors.NotASelector());

        return stored.Status == "archived" ? Result<SelectorSubscriptionModel>.Fail(SubscriptionErrors.ArchivedSelectorLocked())
            : Result<SelectorSubscriptionModel>.Ok(stored);
    }

    private static Result<SelectorUpdateModel> Refused(Result<SelectorSubscriptionModel> result) =>
        Result<SelectorUpdateModel>.Fail(((Result<SelectorSubscriptionModel>.Failure)result).Error);

    /// <summary>Tells whether a window holds more than a change judges; posts the log holds do not count.</summary>
    private static bool IsWindowTooLarge(IReadOnlyList<SelectorCandidate> candidates) =>
        candidates.Count(candidate => !candidate.WasSeen) > SelectorRules.MaxWindowPosts;

    /// <summary>Asks each selector-change hook what the change stores with itself.</summary>
    private async Task<IReadOnlyList<SelectorUpdateWrite>> PrepareHooksAsync(NpgsqlConnection connection, Guid? subscriptionId, SubscriptionSelector selector,
        DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        var writes = new List<SelectorUpdateWrite>();
        foreach (var hook in hooks)
            writes.Add(await hook.OnPreparingAsync(connection, subscriptionId, selector, windowSinceUtc, cancellationToken));

        return writes;
    }

    /// <summary>Calls each selector-change hook after the commit; a failing hook is logged and ignored.</summary>
    private async Task RunHooksAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        foreach (var hook in hooks)
        {
            try
            {
                await hook.OnUpdatedAsync(subscriptionId, windowSinceUtc, cancellationToken);
            }
            catch (Exception exception)
            {
                string hookType = hook.GetType().Name;
                LogSelectorHookFailed(hookType, subscriptionId, ExceptionNames.NameOf(exception));
            }
        }
    }

    private static string EncodeCursor(Guid subscriptionId, ulong transactionId, long rowId) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{subscriptionId:N}:{transactionId}:{rowId}"));

    private static bool TryCursor(Guid subscriptionId, string? cursor, out ulong transactionId, out long rowId)
    {
        transactionId = 0; rowId = 0;

        if (string.IsNullOrEmpty(cursor)) return true;
        if (cursor.Length > 256) return false;

        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split(':');
            return parts.Length == 3 && Guid.TryParseExact(parts[0], "N", out var owner) && owner == subscriptionId
                && ulong.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out transactionId)
                && long.TryParse(parts[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out rowId) && rowId >= 0;
        }
        catch (FormatException) { return false; }
    }

    private static JsonElement RenderPayload(JsonElement payload, string? schema, ApplicationDeadlineMappers deadlineMappers)
    {
        if (schema != PostEnvelopeConstants.EventSchema || !payload.TryGetProperty("base", out var envelope)
            || envelope.ValueKind != JsonValueKind.Object) return payload;

        // A projection with SCFD's mapping stamp is rendered again by the current mapper; one without stays as stored.
        JsonElement? stored = envelope.TryGetProperty("extras", out var extras) && extras.ValueKind == JsonValueKind.Object
            && extras.TryGetProperty("event", out var storedEvent) && storedEvent.ValueKind == JsonValueKind.Object ? storedEvent : null;
        JsonElement mapped;
        if (stored is { } own && !own.TryGetProperty("mapping", out _))
            mapped = own;
        else if (envelope.Deserialize<PostEnvelope>(JsonOptionsConstants.Default) is { } post && EventSchemaMapper.Map(post, deadlineMappers) is { } projection)
            mapped = projection;
        else if (stored is { } fallback)
            mapped = fallback;
        else
            return payload;
        return EventPayloadRules.Render(mapped, payload);
    }

    /// <summary>Returns the payload with its top-level <c>context</c> set to the event's stored context.</summary>
    private static JsonElement WithContext(JsonElement payload, IReadOnlyDictionary<string, string> context)
    {
        if (payload.ValueKind != JsonValueKind.Object) return payload;

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var property in payload.EnumerateObject())
                if (property.Name != "context") property.WriteTo(writer);
            writer.WritePropertyName("context");
            JsonSerializer.SerializeToElement(context, JsonOptionsConstants.Default).WriteTo(writer);
            writer.WriteEndObject();
        }

        return JsonSerializer.Deserialize<JsonElement>(stream.ToArray());
    }

    [LoggerMessage(EventId = 1702, Level = LogLevel.Warning,
        Message = "Selector change hook {HookType} failed for subscription {SubscriptionId} ({ExceptionType})")]
    private partial void LogSelectorHookFailed(string hookType, Guid subscriptionId, string exceptionType);
}
