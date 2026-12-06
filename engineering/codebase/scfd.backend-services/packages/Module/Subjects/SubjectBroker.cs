using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Resolves posts into subjects and serves the operator's reads and corrections over PostgreSQL.</summary>
internal sealed class SubjectBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IOptionsMonitor<SubjectOptions> options,
    TimeProvider time,
    ILogger<SubjectBroker> logger,
    IEventMatchAdvisor? advisor = null) : ISubjectBroker
{
    private const int MaxBackfill = 100_000;
    private const int MaxMergeHops = 10;
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromDays(1);

    /// <inheritdoc />
    public async Task<Result<SubjectResolveModel>> ResolveAsync(Guid postId, bool dryRun = false, CancellationToken cancellationToken = default)
    {
        var advice = dryRun || advisor is null ? null
            : await SubjectMatchLookup.AdviseAsync(dataSource, advisor, logger, postId, null, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var outcome = await ResolveAsync(connection, transaction, postId, null, cancellationToken, advice);
        if (outcome is Result<SubjectResolveModel>.Success && !dryRun)
            await transaction.CommitAsync(cancellationToken);
        else
            await transaction.RollbackAsync(cancellationToken);

        return outcome is Result<SubjectResolveModel>.Success { Value: var resolved } ? Result<SubjectResolveModel>.Ok(resolved with { IsDryRun = dryRun })
            : outcome;
    }

    /// <inheritdoc />
    public async Task<Result<int>> BackfillAsync(SubjectBackfillRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Limit is < 1 or > MaxBackfill)
            return Result<int>.Fail(AppErrorFactory.Validation($"The limit must be between 1 and {MaxBackfill}."));
        if (!options.CurrentValue.Enabled)
            return Result<int>.Fail(AppErrorFactory.Conflict($"Enable {SubjectConstants.SectionName}:Enabled so the worker resolves what a backfill queues."));

        return Result<int>.Ok(await PostgresSubjectRepository.BackfillAsync(dataSource, request.SinceUtc?.ToUniversalTime(), request.Limit, time.GetUtcNow(),
            cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<SubjectDetailModel>> GetAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var subject = await PostgresSubjectRepository.ReadSubjectAsync(connection, null, subjectId, cancellationToken);
        for (int hop = 0; subject?.MergedInto is { } into && hop < MaxMergeHops; hop++)
            subject = await PostgresSubjectRepository.ReadSubjectAsync(connection, null, into, cancellationToken);

        if (subject is null)
            return Result<SubjectDetailModel>.Fail(AppErrorFactory.NotFound("Subject not found."));

        var occurrences = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, null, subject.Id, cancellationToken);
        var relations = await PostgresSubjectRepository.ReadRelationsAsync(connection, subject.Id, cancellationToken);

        return Result<SubjectDetailModel>.Ok(new SubjectDetailModel
        {
            Subject = Model(subject),
            RequestedId = subject.Id == subjectId ? null : subjectId,
            Years = [.. occurrences.GroupBy(row => row.Starts.Year).OrderBy(group => group.Key).Select(group => new SubjectYearModel
            {
                Year = group.Key, Occurrences = [.. group.OrderBy(row => row.Starts).Select(Model)],
            })],
            Relations = relations,
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectSearchHitModel>>> SearchAsync(SubjectSearchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string text = request.Query?.Trim() ?? "";

        if (text.Length is 0 or > 300)
            return Result<IReadOnlyList<SubjectSearchHitModel>>.Fail(AppErrorFactory.Validation("The query must be 1 to 300 characters."));
        if (request.Limit is < 1 or > 100)
            return Result<IReadOnlyList<SubjectSearchHitModel>>.Fail(AppErrorFactory.Validation("The limit must be between 1 and 100."));

        string? type = request.SubjectType?.Trim().ToLowerInvariant();

        if (type is not (null or SubjectConstants.EventType or SubjectConstants.ListingType))
            return Result<IReadOnlyList<SubjectSearchHitModel>>.Fail(AppErrorFactory.Validation("The type is event or listing."));

        string? domain = request.Domain?.Trim().ToLowerInvariant();

        if (domain is not null && !PostExtractionDemand.IsValid(new PostExtractionWant { SubjectType = SubjectConstants.EventType, Domain = domain }))
            return Result<IReadOnlyList<SubjectSearchHitModel>>.Fail(AppErrorFactory.Validation("The domain is a taxonomy key such as style-fashion."));

        string key = SubjectNames.Key(text);
        IReadOnlyList<SubjectSearchHitModel> hits = await PostgresSubjectRepository.SearchAsync(dataSource, key.Length > 0 ? [key] : [], text, type, domain,
            request.Limit, cancellationToken);

        return Result<IReadOnlyList<SubjectSearchHitModel>>.Ok(hits);
    }

    /// <inheritdoc />
    public async Task<Result<SubjectMergeModel>> MergeAsync(Guid fromId, Guid intoId, CancellationToken cancellationToken = default)
    {
        if (fromId == intoId)
            return Result<SubjectMergeModel>.Fail(AppErrorFactory.Validation("A subject cannot merge into itself."));

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var pair = await PairAsync(connection, transaction, fromId, intoId, cancellationToken);

        if (pair is not Result<(SubjectRow, SubjectRow)>.Success { Value: var (from, into) })
            return Result<SubjectMergeModel>.Fail(((Result<(SubjectRow, SubjectRow)>.Failure)pair).Error);
        if (from.SubjectType != into.SubjectType)
            return Result<SubjectMergeModel>.Fail(AppErrorFactory.Validation("Only subjects of one type merge."));
        if (await PostgresSubjectRepository.WasKeptApartAsync(connection, transaction, from.Id, into.Id, cancellationToken))
            return Result<SubjectMergeModel>.Fail(AppErrorFactory.Conflict("The subjects are kept apart."));

        var now = time.GetUtcNow();
        var settings = options.CurrentValue;
        var resolver = new SubjectResolver(connection, transaction, settings, now);
        var fromRows = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, from.Id, cancellationToken);
        var intoRows = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, into.Id, cancellationToken);
        var intoBefore = SubjectEventLog.Take(into, intoRows);
        var repoint = new List<(Guid From, Guid To)>();
        int moved = 0;
        foreach (var row in fromRows)
        {
            if (row.IsPredicted)
            {
                row.IsDeleted = true;
                continue;
            }

            moved++;
            var match = resolver.Match(intoRows, new EventSpan(row.Starts, row.Ends, row.Precision, row.Certainty), SubjectNames.Year(row.Label));

            if (match is { IsPredicted: false })
            {
                Fold(row, match, now);
                repoint.Add((row.Id, match.Id));
                row.IsDeleted = true;
                continue;
            }

            if (match is { IsPredicted: true })
            {
                repoint.Add((match.Id, row.Id));
                match.IsDeleted = true;
            }
            row.SubjectId = into.Id;
            row.IsDirty = true;
            intoRows.Add(row);
        }
        foreach (var (old, replacement) in repoint)
            await connection.ExecuteAsync(transaction, "UPDATE scfd.subject_relations SET occurrence_id=@to WHERE occurrence_id=@from",
                cancellationToken, ("from", old), ("to", replacement));

        int relations = await connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.subject_relations WHERE subject_id=@from AND post_id IN (SELECT post_id FROM scfd.subject_relations WHERE subject_id=@into);
            UPDATE scfd.subject_relations SET subject_id=@into WHERE subject_id=@from
            """, cancellationToken, ("from", from.Id), ("into", into.Id));
        await connection.ExecuteAsync(transaction, """
            UPDATE scfd.subject_flags SET candidate_id=@into WHERE candidate_id=@from;
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at)
            SELECT LEAST(@into,other),GREATEST(@into,other),@now FROM (
                SELECT CASE WHEN left_subject_id=@from THEN right_subject_id ELSE left_subject_id END AS other FROM scfd.subject_keep_apart
                WHERE (left_subject_id=@from OR right_subject_id=@from)) pairs
            WHERE other<>@into ON CONFLICT DO NOTHING;
            DELETE FROM scfd.subject_keep_apart WHERE (left_subject_id=@from OR right_subject_id=@from);
            UPDATE scfd.subjects SET merged_into=@into,updated_at=@now WHERE merged_into=@from
            """, cancellationToken, ("from", from.Id), ("into", into.Id), ("now", now));

        into.AddAlias(from.Name);
        foreach (var alias in from.Aliases)
            into.AddAlias(alias);
        into.PrimaryDomain ??= from.PrimaryDomain;
        SubjectJson.FillMissing(into.Facts, from.Facts);
        into.FirstSeenAt = from.FirstSeenAt < into.FirstSeenAt ? from.FirstSeenAt : into.FirstSeenAt;
        into.LastSeenAt = from.LastSeenAt > into.LastSeenAt ? from.LastSeenAt : into.LastSeenAt;
        if (into.SubjectType == SubjectConstants.ListingType)
            into.Facts["priceSpread"] = SubjectResolver.Spread(
                await PostgresSubjectRepository.ReadOffersAsync(connection, transaction, into.Id, cancellationToken));
        else
            resolver.Recompute(into, intoRows);
        from.MergedInto = into.Id;

        await PostgresSubjectRepository.SaveOccurrencesAsync(connection, transaction, intoRows.Concat(fromRows).Distinct(), now, cancellationToken);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, into, now, cancellationToken);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, from, now, cancellationToken);
        await SubjectEventLog.AppendAsync(connection, transaction,
            [SubjectEventLog.Merged(from, into.Id, now), .. SubjectEventLog.Diff(intoBefore, into, intoRows, null, now)], cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<SubjectMergeModel>.Ok(new SubjectMergeModel { FromId = from.Id, IntoId = into.Id, Relations = relations, Occurrences = moved });
    }

    /// <inheritdoc />
    public async Task<Result<SubjectKeepApartModel>> SplitAsync(Guid leftId, Guid rightId, CancellationToken cancellationToken = default)
    {
        if (leftId == rightId)
            return Result<SubjectKeepApartModel>.Fail(AppErrorFactory.Validation("A subject cannot be kept apart from itself."));

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var pair = await PairAsync(connection, transaction, leftId, rightId, cancellationToken);

        if (pair is not Result<(SubjectRow, SubjectRow)>.Success { Value: var (left, right) })
            return Result<SubjectKeepApartModel>.Fail(((Result<(SubjectRow, SubjectRow)>.Failure)pair).Error);

        var now = time.GetUtcNow();
        int created = await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at)
            VALUES(LEAST(@left,@right),GREATEST(@left,@right),@now) ON CONFLICT DO NOTHING
            """, cancellationToken, ("left", leftId), ("right", rightId), ("now", now));
        var low = (Guid)(await connection.ScalarAsync(transaction, "SELECT LEAST(CAST(@left AS uuid),CAST(@right AS uuid))",
            cancellationToken, ("left", leftId), ("right", rightId)))!;
        if (created > 0)
            await SubjectEventLog.AppendAsync(connection, transaction,
                [SubjectEventLog.Split(left, right.Id, now), SubjectEventLog.Split(right, left.Id, now)], cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<SubjectKeepApartModel>.Ok(new SubjectKeepApartModel
        {
            LeftId = low, RightId = low == leftId ? rightId : leftId, IsCreated = created > 0,
        });
    }

    /// <inheritdoc />
    public async Task<Result<SubjectReportModel>> ReportAsync(CancellationToken cancellationToken = default) =>
        Result<SubjectReportModel>.Ok(await PostgresSubjectRepository.CountAsync(dataSource, cancellationToken));

    /// <inheritdoc />
    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        string owner = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";
        int batch = advisor is null ? settings.BatchSize : Math.Min(settings.BatchSize, 3);
        var claims = await PostgresSubjectRepository.ClaimAsync(dataSource, owner, time.GetUtcNow(), settings.LeaseDuration, batch, cancellationToken);
        foreach (var claim in claims)
        {
            try
            {
                var advice = advisor is null ? null
                    : await SubjectMatchLookup.AdviseAsync(dataSource, advisor, logger, claim.PostId, claim.ContentHash, cancellationToken);
                await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                var result = await ResolveAsync(connection, transaction, claim.PostId, claim.ContentHash, cancellationToken, advice);
                await transaction.CommitAsync(cancellationToken);
                if (result is Result<SubjectResolveModel>.Failure { Error: var error })
                    logger.LogDebug("Subject resolution of post {PostId} dropped: {Reason}", claim.PostId, error.Message);
                await PostgresSubjectRepository.SettleAsync(dataSource, claim, done: true, null, null, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "Subject resolution failed for post {PostId}; it retries later", claim.PostId);
                var retry = time.GetUtcNow() + TimeSpan.FromTicks(Math.Min(MaxRetryDelay.Ticks, settings.RetryDelay.Ticks * Math.Max(1, claim.Attempts)));
                await PostgresSubjectRepository.SettleAsync(dataSource, claim, done: false, retry, error.GetType().Name, cancellationToken);
            }
        }

        return claims.Count;
    }

    /// <summary>Moves stored predictions the clock has passed: each open event whose predicted run lies before today gets its
    /// prediction recomputed (<see cref="SubjectResolver.Recompute"/>), one period on or withdrawn, in its own transaction under
    /// its container's lock, with the change-feed rows. The subject worker calls it once a UTC day.</summary>
    /// <param name="dataSource">The module's data source.</param>
    /// <param name="options">The subject options; their cadence settings apply.</param>
    /// <param name="now">The pass's time; its UTC date is today.</param>
    /// <param name="ct">The token that cancels the pass.</param>
    /// <returns>The number of events whose prediction moved or was withdrawn.</returns>
    internal static async Task<int> RollPredictionsAsync(NpgsqlDataSource dataSource, SubjectOptions options, DateTimeOffset now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var stale = new List<Guid>();
        await using (var connection = await dataSource.OpenConnectionAsync(ct))
        await using (var command = connection.Command(null, """
                         SELECT DISTINCT o.subject_id FROM scfd.subject_occurrences o JOIN scfd.subjects e ON e.id=o.subject_id
                         WHERE o.is_predicted AND o.starts<@today AND e.merged_into IS NULL AND e.subject_type=@type
                         ORDER BY o.subject_id
                         """, ("today", today), ("type", SubjectConstants.EventType)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                stale.Add(reader.GetGuid(0));

        int changed = 0;
        foreach (var subjectId in stale)
        {
            await using var connection = await dataSource.OpenConnectionAsync(ct);
            await using var transaction = await connection.BeginTransactionAsync(ct);
            if (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, subjectId, ct) is not { MergedInto: null } found)
                continue;

            await PostgresSubjectRepository.LockAsync(connection, transaction, ct);
            if (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, subjectId, ct) is not { MergedInto: null } subject)
                continue;

            var rows = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, subjectId, ct);
            var before = SubjectEventLog.Take(subject, rows);
            var (cadence, confidence) = (subject.Cadence, subject.CadenceConfidence);
            new SubjectResolver(connection, transaction, options, now).Recompute(subject, rows);
            var events = SubjectEventLog.Diff(before, subject, rows, null, now);
            if (events.Count == 0)
                continue;

            await PostgresSubjectRepository.SaveOccurrencesAsync(connection, transaction, rows, now, ct);
            if (subject.Cadence != cadence || subject.CadenceConfidence != confidence)
                await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
            await SubjectEventLog.AppendAsync(connection, transaction, events, ct);
            await transaction.CommitAsync(ct);
            changed++;
        }

        return changed;
    }

    /// <summary>Resolves a post inside the caller's transaction; with <paramref name="expectedHash"/>, only while the post's
    /// content still has that hash.</summary>
    private async Task<Result<SubjectResolveModel>> ResolveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        byte[]? expectedHash, CancellationToken ct, EventMatchSuggestion? advice)
    {
        var post = await PostgresSubjectRepository.ReadPostAsync(connection, transaction, postId, ct);

        if (post is null || !post.IsCurrent)
            return Result<SubjectResolveModel>.Fail(AppErrorFactory.NotFound("Post not found, or merged or purged."));
        if (expectedHash is not null && !expectedHash.AsSpan().SequenceEqual(post.ContentHash))
            return Result<SubjectResolveModel>.Fail(AppErrorFactory.Conflict("The post's content moved on since it was queued."));

        await PostgresSubjectRepository.LockAsync(connection, transaction, ct);
        var answers = await PostgresSubjectRepository.ReadAnswersAsync(connection, transaction, postId, post.ContentHash, ct);

        if (answers.Count == 0)
            return Result<SubjectResolveModel>.Fail(AppErrorFactory.Conflict(
                "Extract the post first: its current title and text have no done extraction answer."));

        var tags = await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, postId, post.ContentHash, ct);
        IReadOnlyList<PostTagsDomain> domains = tags?.Domains ?? [];
        var resolver = new SubjectResolver(connection, transaction, options.CurrentValue, time.GetUtcNow(), advice);
        var outcomes = new List<SubjectResolveOutcome>();
        foreach (var answer in answers)
            outcomes.Add(await resolver.ResolveAsync(post, answer, domains, ct));

        return Result<SubjectResolveModel>.Ok(new SubjectResolveModel { PostId = postId, Outcomes = outcomes });
    }

    private static async Task<Result<(SubjectRow, SubjectRow)>> PairAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid leftId,
        Guid rightId, CancellationToken ct)
    {
        var left = await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, leftId, ct);
        var right = await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, rightId, ct);

        if (left is null || right is null)
            return Result<(SubjectRow, SubjectRow)>.Fail(AppErrorFactory.NotFound("Both subjects must exist."));

        await PostgresSubjectRepository.LockAsync(connection, transaction, ct);
        left = (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, leftId, ct))!;
        right = (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, rightId, ct))!;

        if (left.MergedInto is not null || right.MergedInto is not null)
            return Result<(SubjectRow, SubjectRow)>.Fail(AppErrorFactory.Conflict("A merged subject takes no further merge or split."));

        return Result<(SubjectRow, SubjectRow)>.Ok((left, right));
    }

    /// <summary>Folds an occurrence of the merged subject into the same edition of the one that stays: its history joins,
    /// stated dates replace estimated ones, and a status beyond <c>scheduled</c> carries over.</summary>
    private static void Fold(OccurrenceRow from, OccurrenceRow into, DateTimeOffset now)
    {
        foreach (var entry in from.History)
            into.History.Add(entry?.DeepClone());
        if (into.Certainty == "estimated" && from.Certainty == "stated")
        {
            into.Starts = from.Starts;
            into.Ends = from.Ends;
            into.Precision = from.Precision;
            into.Certainty = from.Certainty;
        }
        if (into.Status is OccurrenceStatus.Scheduled or OccurrenceStatus.Unknown && from.Status is not (OccurrenceStatus.Scheduled or OccurrenceStatus.Unknown))
            into.Status = from.Status;
        into.Place ??= from.Place?.DeepClone() as JsonObject;
        into.History.Add(new JsonObject
        {
            ["field"] = "merged", ["from"] = from.Id.ToString("D"), ["to"] = into.Id.ToString("D"),
            ["at"] = now.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture),
        });
        into.IsDirty = true;
    }

    private static SubjectModel Model(SubjectRow subject) => new()
    {
        Id = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, NameKey = subject.NameKey,
        Aliases = subject.Aliases, PrimaryDomain = subject.PrimaryDomain, Facts = Element(subject.Facts)!.Value, Status = subject.Status,
        Cadence = subject.Cadence, CadenceConfidence = subject.CadenceConfidence, FirstSeenAtUtc = subject.FirstSeenAt,
        LastSeenAtUtc = subject.LastSeenAt, MergedInto = subject.MergedInto,
    };

    private static SubjectOccurrenceModel Model(OccurrenceRow row) => new()
    {
        Id = row.Id, Label = row.Label, Starts = row.Starts, Ends = row.Ends, Precision = row.Precision, Certainty = row.Certainty,
        IsPredicted = row.IsPredicted, Status = row.Status, Place = Element(row.Place), History = Element(row.History)!.Value,
    };

    private static JsonElement? Element(JsonNode? node) =>
        node is null ? null : JsonDocument.Parse(node.ToJsonString()).RootElement.Clone();
}
