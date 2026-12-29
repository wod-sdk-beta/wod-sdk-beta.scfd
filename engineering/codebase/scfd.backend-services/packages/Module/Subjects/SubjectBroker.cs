using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Resolves posts into subjects and serves the operator's reads and corrections over PostgreSQL.</summary>
internal sealed partial class SubjectBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IOptionsMonitor<SubjectOptions> options,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<SubjectBroker> logger,
    IProcessingBudget budget,
    IServiceProvider services) : ISubjectBroker
{
    private const int MaxBackfill = 100_000;
    private const int MaxMergeHops = 10;

    /// <summary>Holds the host's advisor on an event's identity; none on a host without one.</summary>
    private readonly IEventMatchAdvisor? advisor = services.GetService<IEventMatchAdvisor>();

    /// <inheritdoc />
    public async Task<Result<SubjectResolveModel>> ResolveAsync(Guid postId, bool dryRun = false, CancellationToken cancellationToken = default)
    {
        var advice = dryRun || advisor is null ? null
            : await SubjectMatchLookup.AdviseAsync(dataSource, advisor, budget, options.CurrentValue, clock, timeProvider, logger, postId, null,
                cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var outcome = await ResolveAsync(connection, transaction, postId, null, cancellationToken, advice);
        // A refused resolution may still have closed a flag.
        if (dryRun)
            await transaction.RollbackAsync(cancellationToken);
        else
            await transaction.CommitAsync(cancellationToken);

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

        return Result<int>.Ok(await PostgresSubjectRepository.BackfillAsync(dataSource, request.SinceUtc?.ToUniversalTime(), request.Limit, clock.UtcNow,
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
        var years = occurrences.SelectMany(row => Enumerable.Range(row.Starts.Year, (row.Ends ?? row.Starts).Year - row.Starts.Year + 1))
            .Distinct().Order();

        return Result<SubjectDetailModel>.Ok(new SubjectDetailModel
        {
            Subject = Model(subject),
            RequestedId = subject.Id == subjectId ? null : subjectId,
            Years = [.. years.Select(year => new SubjectYearModel
            {
                Year = year,
                Occurrences = [.. occurrences.Where(row => SubjectQueryRules.IsInYear(SubjectEventLog.Model(row), year)).OrderBy(row => row.Starts).Select(Model)],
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

        if (pair is not Result<(SubjectEntity, SubjectEntity)>.Success { Value: var (from, into) })
            return Result<SubjectMergeModel>.Fail(((Result<(SubjectEntity, SubjectEntity)>.Failure)pair).Error);
        if (from.SubjectType != into.SubjectType)
            return Result<SubjectMergeModel>.Fail(AppErrorFactory.Validation("Only subjects of one type merge."));
        if (await PostgresSubjectRepository.WasKeptApartAsync(connection, transaction, from.Id, into.Id, cancellationToken))
            return Result<SubjectMergeModel>.Fail(AppErrorFactory.Conflict("The subjects are kept apart."));

        var now = clock.UtcNow;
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
                resolver.Changes.Remove(row);
                continue;
            }

            moved++;
            var match = resolver.Runs.Match(intoRows, new EventSpan(row.Starts, row.Ends, row.Precision, row.Certainty), SubjectNames.Year(row.Label));

            if (match is { IsPredicted: false })
            {
                Fold(row, match, resolver.Changes, now);
                repoint.Add((row.Id, match.Id));
                resolver.Changes.Remove(row);
                continue;
            }

            if (match is { IsPredicted: true })
            {
                repoint.Add((match.Id, row.Id));
                resolver.Changes.Remove(match);
            }
            row.SubjectId = into.Id;
            resolver.Changes.Change(row);
            intoRows.Add(row);
        }
        foreach (var (old, replacement) in repoint)
            await PostgresSubjectRepository.RepointRelationsAsync(connection, transaction, old, replacement, cancellationToken);

        int relations = await PostgresSubjectRepository.MoveRelationsAsync(connection, transaction, from.Id, into.Id, cancellationToken);
        await PostgresSubjectRepository.RedirectMergedAsync(connection, transaction, from.Id, into.Id, now, cancellationToken);

        SubjectEntityRules.AddAlias(into, from.Name);
        foreach (var alias in from.Aliases)
            SubjectEntityRules.AddAlias(into, alias);
        into.PrimaryDomain ??= from.PrimaryDomain;
        SubjectJson.FillMissing(into.Facts, from.Facts);
        into.FirstSeenAt = from.FirstSeenAt < into.FirstSeenAt ? from.FirstSeenAt : into.FirstSeenAt;
        into.LastSeenAt = from.LastSeenAt > into.LastSeenAt ? from.LastSeenAt : into.LastSeenAt;
        if (into.SubjectType == SubjectConstants.ListingType)
            into.Facts["priceSpread"] = ListingFactsMapper.Spread(
                await PostgresSubjectRepository.ReadOffersAsync(connection, transaction, into.Id, cancellationToken));
        else
            await resolver.SettleAsync(into, intoRows, null, cancellationToken);
        from.MergedInto = into.Id;

        await PostgresSubjectRepository.SaveOccurrenceRangeAsync(connection, transaction, intoRows.Concat(fromRows).DistinctBy(row => row.Id),
            resolver.Changes, now, cancellationToken);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, into, now, cancellationToken);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, from, now, cancellationToken);
        await SubjectEventLog.AppendAsync(connection, transaction,
            [SubjectEventLog.Merged(from, into.Id, now), .. SubjectEventLog.Diff(intoBefore, into, intoRows, null, now, resolver.Changes)],
            cancellationToken);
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

        if (pair is not Result<(SubjectEntity, SubjectEntity)>.Success { Value: var (left, right) })
            return Result<SubjectKeepApartModel>.Fail(((Result<(SubjectEntity, SubjectEntity)>.Failure)pair).Error);

        var now = clock.UtcNow;
        int created = await PostgresSubjectRepository.KeepApartAsync(connection, transaction, leftId, rightId, now, cancellationToken);
        var low = await PostgresSubjectRepository.LowerOfAsync(connection, transaction, leftId, rightId, cancellationToken);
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
        string owner = $"{Environment.MachineName}:{Environment.ProcessId}:{RandomNumberGenerator.GetHexString(32, lowercase: true)}";
        // A model call may take most of a lease, so an advised host claims one row at a time.
        int batch = advisor is null ? settings.BatchSize : 1;
        var claims = await PostgresPostWorkRepository.ClaimAsync(dataSource, [SubjectConstants.WorkKind], owner, clock.UtcNow,
            settings.LeaseDuration, batch, cancellationToken);
        // The claim's statement returns them in no set order; a batch is worked oldest queued first, then by post.
        foreach (var claim in claims.OrderBy(claim => claim.QueuedAt).ThenBy(claim => claim.PostId))
        {
            using var scope = logger.BeginClaimScope(claim);
            try
            {
                var advice = advisor is null ? null
                    : await SubjectMatchLookup.AdviseAsync(dataSource, advisor, budget, settings, clock, timeProvider, logger, claim.PostId,
                        claim.ContentHash, cancellationToken);
                await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                var result = await ResolveAsync(connection, transaction, claim.PostId, claim.ContentHash, cancellationToken, advice);
                await transaction.CommitAsync(cancellationToken);
                if (result is Result<SubjectResolveModel>.Failure { Error: var error })
                    LogResolutionDropped(claim.PostId, error.Type);
                await PostgresPostWorkRepository.SettleAsync(connection, null, claim, null, null, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // The type and SQLSTATE only: a store error's own text may quote the post.
                LogResolutionFailed(claim.PostId, ExceptionNames.NameOf(error));
                await PostgresPostWorkRepository.SettleAsync(dataSource, claim,
                    clock.UtcNow + PostgresPostWorkRepository.RetryDelayAfter(claim.Attempts, settings.RetryDelay), error.GetType().Name,
                    cancellationToken);
            }
        }

        return claims.Count;
    }

    /// <summary>Re-checks events whose prediction has passed or whose post was merged or purged; run daily.</summary>
    /// <param name="dataSource">The module's data source.</param>
    /// <param name="options">The subject options; their cadence settings apply.</param>
    /// <param name="now">The pass's time; its UTC date is today.</param>
    /// <param name="ct">The token that cancels the pass.</param>
    /// <returns>The number of events whose runs changed.</returns>
    internal static async Task<int> RollPredictionsAsync(NpgsqlDataSource dataSource, SubjectOptions options, DateTimeOffset now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var stale = await PostgresSubjectRepository.ReadStaleEventsAsync(dataSource, today, ct);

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
            var resolver = new SubjectResolver(connection, transaction, options, now);
            await resolver.SettleAsync(subject, rows, null, ct);
            var events = SubjectEventLog.Diff(before, subject, rows, null, now, resolver.Changes);

            // Saved even when nothing changed: that marks the event as settled.
            await PostgresSubjectRepository.SaveOccurrenceRangeAsync(connection, transaction, rows, resolver.Changes, now, ct);
            await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
            await SubjectEventLog.AppendAsync(connection, transaction, events, ct);
            await transaction.CommitAsync(ct);
            changed += events.Count > 0 ? 1 : 0;
        }

        return changed;
    }

    /// <summary>Resolves a post in the caller's transaction, if its hash is <paramref name="expectedHash"/>.</summary>
    private async Task<Result<SubjectResolveModel>> ResolveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        byte[]? expectedHash, CancellationToken ct, EventMatchSuggestion? advice)
    {
        // Read under the lock: a resolution that waited here must not bind the text the post had before.
        await PostgresSubjectRepository.LockAsync(connection, transaction, ct);
        var post = await PostgresSubjectRepository.ReadPostAsync(connection, transaction, postId, ct);

        if (post is null || !post.IsCurrent)
            return Result<SubjectResolveModel>.Fail(AppErrorFactory.NotFound("Post not found, or merged or purged."));
        if (expectedHash is not null && !expectedHash.AsSpan().SequenceEqual(post.ContentHash))
            return Result<SubjectResolveModel>.Fail(AppErrorFactory.Conflict("The post's content moved on since it was queued."));

        var tags = await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, postId, post.ContentHash, ct);
        var resolver = new SubjectResolver(connection, transaction, options.CurrentValue, clock.UtcNow);
        var outcomes = new List<SubjectResolveOutcome>();
        var ruledOut = tags is null ? [] : PostExtractionConstants.RuledOutBy(tags.SubjectType);
        foreach (string useCase in ruledOut)
            foreach (var subjectId in await resolver.LeaveAsync(post, useCase, ct))
                outcomes.Add(new SubjectResolveOutcome { UseCase = useCase, Outcome = "left", SubjectId = subjectId });

        var answers = await PostgresSubjectRepository.ReadAnswersAsync(connection, transaction, postId, post.ContentHash, ct);
        answers.RemoveAll(answer => ruledOut.Contains(answer.UseCase));

        if (answers.Count == 0 && outcomes.Count == 0)
            return Result<SubjectResolveModel>.Fail(tags is not null && PostExtractionConstants.UseCaseFor(tags.SubjectType) is null
                ? AppErrorFactory.Validation("The post's tags name neither an event nor a listing.")
                : AppErrorFactory.Conflict("Extract the post first: its current title and text have no done extraction answer."));

        foreach (var answer in answers)
            outcomes.Add(await resolver.ResolveAsync(post, answer, tags?.Domains ?? [], advice, ct));

        return Result<SubjectResolveModel>.Ok(new SubjectResolveModel { PostId = postId, Outcomes = outcomes });
    }

    private static async Task<Result<(SubjectEntity, SubjectEntity)>> PairAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid leftId, Guid rightId, CancellationToken ct)
    {
        var left = await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, leftId, ct);
        var right = await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, rightId, ct);

        if (left is null || right is null)
            return Result<(SubjectEntity, SubjectEntity)>.Fail(AppErrorFactory.NotFound("Both subjects must exist."));

        await PostgresSubjectRepository.LockAsync(connection, transaction, ct);
        left = (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, leftId, ct))!;
        right = (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, rightId, ct))!;

        if (left.MergedInto is not null || right.MergedInto is not null)
            return Result<(SubjectEntity, SubjectEntity)>.Fail(AppErrorFactory.Conflict("A merged subject takes no further merge or split."));

        return Result<(SubjectEntity, SubjectEntity)>.Ok((left, right));
    }

    /// <summary>Folds an occurrence of a merged subject into the same edition of the one that stays.</summary>
    private static void Fold(OccurrenceEntity from, OccurrenceEntity into, OccurrenceChanges changes, DateTimeOffset now)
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
        changes.Change(into);
    }

    private static SubjectModel Model(SubjectEntity subject) => new()
    {
        Id = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, NameKey = subject.NameKey,
        Aliases = subject.Aliases, PrimaryDomain = subject.PrimaryDomain, Facts = Element(subject.Facts)!.Value, Status = subject.Status,
        Cadence = subject.Cadence, CadenceConfidence = subject.CadenceConfidence, FirstSeenAtUtc = subject.FirstSeenAt,
        LastSeenAtUtc = subject.LastSeenAt, MergedInto = subject.MergedInto,
    };

    private static SubjectOccurrenceModel Model(OccurrenceEntity row) => new()
    {
        Id = row.Id, Label = row.Label, Starts = row.Starts, Ends = row.Ends, Precision = row.Precision, Certainty = row.Certainty,
        IsPredicted = row.IsPredicted, Status = row.Status, Place = Element(row.Place), History = Element(row.History)!.Value,
    };

    private static JsonElement? Element(JsonNode? node) =>
        node is null ? null : JsonDocument.Parse(node.ToJsonString()).RootElement.Clone();

    [LoggerMessage(EventId = 1605, Level = LogLevel.Debug, Message = "Subject resolution of post {PostId} dropped: {ErrorType}")]
    private partial void LogResolutionDropped(Guid postId, AppErrorType errorType);

    [LoggerMessage(EventId = 1606, Level = LogLevel.Error,
        Message = "Subject resolution failed for post {PostId} ({ExceptionType}); it retries later")]
    private partial void LogResolutionFailed(Guid postId, string exceptionType);
}
