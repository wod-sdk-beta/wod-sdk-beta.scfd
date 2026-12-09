using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Integrates pull subscriptions with a durable transaction-horizon cursor, for channels over one pipeline and
/// for selectors over Layer 1 tags and sources.</summary>
internal sealed class ModuleDeliveryBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    TimeProvider time,
    IEnumerable<IDeliveryPostFilter> filters,
    IEnumerable<ISelectorUpdateHook> hooks,
    ListingFieldMaps listingMaps,
    ILogger<ModuleDeliveryBroker> logger) : IDeliveryBroker
{
    private readonly DeliveryPostFilters postFilters = new(filters, logger, time);

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> SubscribeAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken = default)
    {
        if (declaration?.Context is null) return Invalid<SubscriptionModel>("A subscription and its routing context are required.");
        if (declaration.Selector is not null) return await SubscribeSelectorAsync(declaration, cancellationToken);
        if (declaration.PipelineId is null) return Invalid<SubscriptionModel>("A channel subscription needs its pipeline.");
        if (declaration.Name is not null) return Invalid<SubscriptionModel>("Only a selector subscription has a name.");
        if (CommonProblem(declaration) is { } problem) return Invalid<SubscriptionModel>(problem);
        if (declaration.FilterKey is { } filterKey && (string.IsNullOrWhiteSpace(filterKey) || filterKey.Length > 200 || !postFilters.HasMatch(filterKey)))
            return Invalid<SubscriptionModel>("The requested post filter is not registered or its key is invalid.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);

        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, declaration.TenantId, cancellationToken))
            return Missing<SubscriptionModel>("Active tenant not found.");
        if (await PostgresSubscriptionRepository.ReadPipelineScopeAsync(connection, transaction, declaration.PipelineId.Value, cancellationToken)
            is not { } scopeJson)
            return Missing<SubscriptionModel>("Pipeline not found.");

        var now = time.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % 10));
        var id = Guid.CreateVersion7(now);
        await PostgresSubscriptionRepository.InsertChannelAsync(connection, transaction, id, declaration, now, cancellationToken);

        if (declaration.BackfillModeType != BackfillModeType.None)
        {
            var scope = StoreJson.Read(scopeJson, new PipelineScope());
            var posts = new SortedSet<Guid>();
            foreach (var (postId, url) in await PostgresSubscriptionRepository.ReadChannelPostsAsync(connection, transaction,
                         declaration.PipelineId, declaration.BackfillSinceUtc, cancellationToken))
                if (scope.HasUrl(url))
                    posts.Add(postId);
            foreach (var chunk in posts.Chunk(DeliveryEventWriter.BackfillChunkSize))
            {
                var read = await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, chunk, cancellationToken);
                var events = read.Where(post => postFilters.IsMatch(declaration.FilterKey, post.Base)).Select(post => new DeliveryBackfillEvent(post)).ToArray();
                await DeliveryEventWriter.AppendBackfillAsync(connection, transaction, id, events, now, cancellationToken);
            }
        }

        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, id, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<SubscriptionModel>.Ok(model);
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> GetSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadAsync(connection, null, subscriptionId, cancellationToken);

        return subscription is null ? Missing<SubscriptionModel>("Subscription not found.") : Result<SubscriptionModel>.Ok(subscription);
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
        if (limit is < 1 or > 500) return Invalid<CursorPage<DeliveryEvent>>("The limit must be between 1 and 500.");
        if (!TryCursor(subscriptionId, cursor, out var transactionId, out var rowId))
            return Invalid<CursorPage<DeliveryEvent>>("The cursor is malformed or belongs to a different subscription.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var subscription = await PostgresSubscriptionRepository.ReadAsync(connection, null, subscriptionId, cancellationToken);

        if (subscription is null) return Missing<CursorPage<DeliveryEvent>>("Subscription not found.");

        var rows = new List<(ulong TransactionId, long Id, DeliveryEvent Event)>();
        foreach (var row in await PostgresSubscriptionRepository.ReadEventsAsync(connection, subscriptionId, transactionId, rowId, limit + 1, cancellationToken))
        {
            var matched = row.Matched is null ? null : JsonSerializer.Deserialize<StoredMatch>(row.Matched, JsonOptionsConstants.Default);
            var data = row.Payload is null ? (JsonElement?)null : RenderPayload(JsonSerializer.Deserialize<JsonElement>(row.Payload), subscription.Schema);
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
        if (update?.Selector is null) return Invalid<SelectorUpdateModel>("A selector change needs its selector.");
        if (update.UpdatedBy is { Length: > 200 }) return Invalid<SelectorUpdateModel>("The changer's name is too long.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.LockPostsAsync(transaction, cancellationToken);

        if (await PostgresSubscriptionRepository.ReadSelectorStateAsync(connection, transaction, subscriptionId, cancellationToken)
            is not { } stored)
            return Missing<SelectorUpdateModel>("Subscription not found.");

        var (kind, state, schema, context, storedVersion) = stored;

        if (kind != "selector" || storedVersion is not { } version) return Invalid<SelectorUpdateModel>("Only a selector subscription has a selector.");
        if (state == "archived") return Conflict<SelectorUpdateModel>("An archived subscription cannot change its selector.");

        var selector = SelectorRules.Normalize(update.Selector);

        if (await PostgresSelectorRepository.ValidateAsync(connection, transaction, selector, cancellationToken) is { } problem)
            return Invalid<SelectorUpdateModel>(problem);

        var now = Now();
        var window = update.WindowSinceUtc?.ToUniversalTime() ?? now.AddDays(-SelectorRules.DefaultWindowDays);

        if (window > now) return Invalid<SelectorUpdateModel>("The window's lower bound cannot be in the future.");
        if (window < now.AddDays(-SelectorRules.MaxWindowDays))
            return Invalid<SelectorUpdateModel>($"The window cannot reach back more than {SelectorRules.MaxWindowDays} days.");

        var json = StoreJson.Write(selector);

        if (await PostgresSubscriptionRepository.IsSelectorStoredAsync(connection, transaction, subscriptionId, json, cancellationToken))
            return Result<SelectorUpdateModel>.Ok(new SelectorUpdateModel { Subscription = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, subscriptionId, cancellationToken))!, IsUpdated = false });

        var candidates = await PostgresSelectorRepository.ReadWindowAsync(connection, transaction, subscriptionId, window,
            SelectorRules.MaxWindowPosts + 1, cancellationToken);

        if (candidates.Count > SelectorRules.MaxWindowPosts)
            return Invalid<SelectorUpdateModel>($"The window holds more than {SelectorRules.MaxWindowPosts} posts; narrow it.");

        var next = version + 1;
        await PostgresSubscriptionRepository.UpdateSelectorAsync(connection, transaction, subscriptionId, json, next, cancellationToken);
        var scope = await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, [selector], cancellationToken);
        string suffix = $":s{next}";
        int considered = 0, newMatches = 0, unmatched = 0, rematched = 0, pending = 0;
        foreach (var candidate in candidates)
        {
            if (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, candidate.PostId, cancellationToken) is not { } post) continue;

            considered++;
            var evaluation = SubscriptionSelectorMatcher.Evaluate(
                selector, PostgresSelectorRepository.Facts(post, scope.PostPublishers), scope.Sections, schema, context);

            if (evaluation.VerdictType == SelectorVerdictType.Pending) { pending++; continue; }

            var (type, reason) = !candidate.WasSeen ? (evaluation.VerdictType == SelectorVerdictType.Match ? DeliveryEventType.PostNew : (DeliveryEventType?)null, "backfill")
                : !candidate.IsUnmatched ? (evaluation.VerdictType == SelectorVerdictType.NoMatch ? DeliveryEventType.PostUnmatched : (DeliveryEventType?)null, "resync")
                : (evaluation.VerdictType == SelectorVerdictType.Match ? DeliveryEventType.PostChanged : (DeliveryEventType?)null, "resync");

            if (type is not { } appended) continue;
            if (await DeliveryEventWriter.AppendOneAsync(connection, transaction, subscriptionId, post, appended, null, null, reason, now, cancellationToken,
                    PostgresSelectorRepository.Matched(next, evaluation), suffix) == 0) continue;

            if (type == DeliveryEventType.PostNew) newMatches++;
            else if (type == DeliveryEventType.PostUnmatched) unmatched++;
            else rematched++;
        }
        await PostgresSubscriptionRepository.InsertSelectorVersionAsync(connection, transaction, subscriptionId, next, json, window, (considered, newMatches, unmatched, rematched, pending), update.UpdatedBy, now, cancellationToken);
        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, subscriptionId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);
        await RunHooksAsync(subscriptionId, window, cancellationToken);

        return Result<SelectorUpdateModel>.Ok(new SelectorUpdateModel
        {
            Subscription = model, IsUpdated = true, WindowSinceUtc = window, Considered = considered, NewMatches = newMatches,
            Unmatched = unmatched, Rematched = rematched, Pending = pending,
        });
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionModel>> SetStateAsync(Guid subscriptionId, SubscriptionStatus state, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(state)) return Invalid<SubscriptionModel>("The subscription state is not one of active, suspended or archived.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.LockPostsAsync(transaction, cancellationToken);

        if (await PostgresSubscriptionRepository.ReadStateAsync(connection, transaction, subscriptionId, cancellationToken) is not { } current)
            return Missing<SubscriptionModel>("Subscription not found.");

        var wanted = state.ToString().ToLowerInvariant();
        if (current != wanted)
        {
            if (current == "archived") return Conflict<SubscriptionModel>("An archived subscription stays archived.");

            await PostgresSubscriptionRepository.UpdateStateAsync(connection, transaction, subscriptionId, wanted, cancellationToken);
        }
        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, subscriptionId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<SubscriptionModel>.Ok(model);
    }

    /// <summary>Subscribes a tenant to a selector over one container and backfills the live posts it matches.</summary>
    private async Task<Result<SubscriptionModel>> SubscribeSelectorAsync(SubscriptionDeclaration declaration, CancellationToken cancellationToken)
    {
        if (declaration.PipelineId is not null) return Invalid<SubscriptionModel>("A selector subscription follows no pipeline; its sources are in the selector.");
        if (declaration.FilterKey is not null) return Invalid<SubscriptionModel>("A selector subscription takes no filter key; its selector is the filter.");
        if (!SelectorRules.IsName(declaration.Name))
            return Invalid<SubscriptionModel>("A selector subscription needs a name: a lowercase letter or digit, then up to 63 letters, digits or hyphens.");
        if (CommonProblem(declaration) is { } common) return Invalid<SubscriptionModel>(common);

        var selector = SelectorRules.Normalize(declaration.Selector!);

        if (SelectorRules.Validate(selector) is { } shape) return Invalid<SubscriptionModel>(shape);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);

        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, declaration.TenantId, cancellationToken))
            return Missing<SubscriptionModel>("Active tenant not found.");
        if (await PostgresSubscriptionRepository.IsNameTakenAsync(connection, transaction, declaration.TenantId, declaration.Name, cancellationToken))
            return Conflict<SubscriptionModel>($"The tenant already has a subscription named '{declaration.Name}'.");
        if (await PostgresSelectorRepository.ValidateAsync(connection, transaction, selector, cancellationToken) is { } problem)
            return Invalid<SubscriptionModel>(problem);

        var now = Now();
        var id = Guid.CreateVersion7(now);
        var since = declaration.BackfillModeType == BackfillModeType.Since ? declaration.BackfillSinceUtc?.ToUniversalTime() : null;
        var json = StoreJson.Write(selector);

        try
        {
            await PostgresSubscriptionRepository.InsertSelectorAsync(connection, transaction, id, declaration, since, json, now, cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Conflict<SubscriptionModel>($"The tenant already has a subscription named '{declaration.Name}'.");
        }

        int considered = 0, newMatches = 0, pending = 0;

        if (declaration.BackfillModeType != BackfillModeType.None)
        {
            var scope = await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, [selector], cancellationToken);
            var posts = await PostgresSubscriptionRepository.ReadLivePostIdsAsync(connection, transaction, since, cancellationToken);
            foreach (var chunk in posts.Chunk(DeliveryEventWriter.BackfillChunkSize))
            {
                var events = new List<DeliveryBackfillEvent>();
                foreach (var post in await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, chunk, cancellationToken))
                {
                    considered++;
                    var evaluation = SubscriptionSelectorMatcher.Evaluate(
                        selector, PostgresSelectorRepository.Facts(post, scope.PostPublishers), scope.Sections, declaration.Schema, declaration.Context);
                    if (evaluation.VerdictType == SelectorVerdictType.Pending) pending++;
                    else if (evaluation.VerdictType == SelectorVerdictType.Match)
                        events.Add(new DeliveryBackfillEvent(post, PostgresSelectorRepository.Matched(1, evaluation)));
                }
                newMatches += await DeliveryEventWriter.AppendBackfillAsync(connection, transaction, id, events, now, cancellationToken);
            }
        }
        await PostgresSubscriptionRepository.InsertSelectorVersionAsync(connection, transaction, id, 1, json, since, (considered, newMatches, 0, 0, pending), null, now, cancellationToken);

        var model = (await PostgresSubscriptionRepository.ReadAsync(connection, transaction, id, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);
        await RunHooksAsync(id, since, cancellationToken);

        return Result<SubscriptionModel>.Ok(model);
    }

    /// <summary>Calls each selector-change hook after the change committed; a hook that fails is logged and never fails the write.</summary>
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
                logger.LogWarning(exception, "Selector change hook {Hook} failed for subscription {SubscriptionId}", hook.GetType().Name, subscriptionId);
            }
        }
    }

    /// <summary>Returns the first problem in what every declaration shares: its backfill, routing context and schema.</summary>
    private string? CommonProblem(SubscriptionDeclaration declaration)
    {
        if (!Enum.IsDefined(declaration.BackfillModeType) || (declaration.BackfillModeType == BackfillModeType.Since) != declaration.BackfillSinceUtc.HasValue)
            return "A since-backfill requires its lower bound; other modes do not accept one.";
        if (declaration.BackfillSinceUtc > time.GetUtcNow())
            return "The backfill lower bound cannot be in the future.";
        if (declaration.Context.Count > 64 || declaration.Context.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 256 || pair.Value is null || pair.Value.Length > 4096))
            return "Subscription context exceeds its size limits.";

        return declaration.Schema is { Length: > 200 } ? "The schema identifier is too long." : null;
    }

    /// <summary>Returns the clock's now, cut to the microsecond PostgreSQL keeps.</summary>
    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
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

    private static JsonElement RenderPayload(JsonElement payload, string? schema)
    {
        if (schema != PostEnvelopeConstants.EventSchema || !payload.TryGetProperty("base", out var envelope)
            || envelope.ValueKind != JsonValueKind.Object) return payload;

        // A stored projection without SCFD's mapping stamp is a reader's own and wins. One with the stamp came from
        // EventSchemaMapper, so the current mapper renders it again from the stored post, on today's wire.
        JsonElement? stored = envelope.TryGetProperty("extras", out var extras) && extras.ValueKind == JsonValueKind.Object
            && extras.TryGetProperty("event", out var storedEvent) && storedEvent.ValueKind == JsonValueKind.Object ? storedEvent : null;
        JsonElement mapped;
        if (stored is { } own && !own.TryGetProperty("mapping", out _))
            mapped = own;
        else if (envelope.Deserialize<PostEnvelope>(JsonOptionsConstants.Default) is { } post && EventSchemaMapper.Map(post) is { } projection)
            mapped = projection;
        else if (stored is { } fallback)
            mapped = fallback;
        else
            return payload;
        var values = mapped.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone());
        if (values.TryGetValue("links", out var contentLinks)) values["contentLinks"] = contentLinks;
        foreach (var (source, target) in new[] { ("id", "postId"), ("revision", "revision"), ("status", "status"), ("links", "links"), ("fieldSources", "fieldSources"), ("mergedInto", "mergedInto") })
            if (payload.TryGetProperty(source, out var value)) values[target] = value.Clone();
        if (payload.TryGetProperty("links", out var links) && Capture(links) is { } capture) values["capture"] = capture;

        return JsonSerializer.SerializeToElement(values);
    }

    /// <summary>Names the newest capture behind the revision: its id, time and URL, from the post's captured links.</summary>
    private static JsonElement? Capture(JsonElement links)
    {
        if (links.ValueKind != JsonValueKind.Array) return null;

        var newest = links.EnumerateArray()
            .Where(link => link.ValueKind == JsonValueKind.Object
                && link.TryGetProperty("captureId", out var id) && id.ValueKind == JsonValueKind.String
                && link.TryGetProperty("capturedAtUtc", out var at) && at.ValueKind == JsonValueKind.String)
            .OrderByDescending(link => link.GetProperty("capturedAtUtc").GetDateTimeOffset())
            .Cast<JsonElement?>()
            .FirstOrDefault();
        return newest is not { } link ? null : JsonSerializer.SerializeToElement(new
        {
            captureId = link.GetProperty("captureId").GetString(),
            capturedAtUtc = link.GetProperty("capturedAtUtc").GetString(),
            url = link.TryGetProperty("url", out var url) ? url.GetString() : null,
        });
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

    private static Result<T> Invalid<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Validation(message));
    private static Result<T> Conflict<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Conflict(message));
    private static Result<T> Missing<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.NotFound(message));
}
