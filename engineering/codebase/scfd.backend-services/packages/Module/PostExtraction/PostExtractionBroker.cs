using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Extracts tagged posts through the shared AI runner and stores each checked answer.</summary>
internal sealed partial class PostExtractionBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    PostExtractionGate gate,
    PostSections sections,
    ListingFieldMaps listingMaps,
    ModulePostBroker posts,
    IOptions<PostExtractionOptions> options,
    IProcessingBudget budget,
    IServiceProvider services,
    IUtcClock clock,
    IValidator<PostExtractionBackfillRequest> backfillValidator,
    IValidator<PostReportWindow> reportValidator,
    ILogger<PostExtractionBroker> logger) : IPostExtractionBroker
{
    private const int LatencySample = 1000;

    /// <inheritdoc />
    public async Task<Result<PostExtractionRunModel>> RunAsync(
        Guid postId,
        bool dryRun = false,
        CancellationToken cancellationToken = default)
    {
        if (services.GetService<IAiRunner>() is null)
            return Result<PostExtractionRunModel>.Fail(PostPassErrors.AiRunnerMissing());
        if (await budget.ReadAsync(cancellationToken) is { Status: BudgetStatus.Hard } exhausted)
            return Result<PostExtractionRunModel>.Fail(exhausted.Refusal());

        var readAt = await ReadSettledTimeAsync(cancellationToken);
        var subject = await PostgresPostTagsRepository.ReadSubjectAsync(dataSource, listingMaps, postId, cancellationToken);

        if (subject is null || !subject.IsCurrent)
            return Result<PostExtractionRunModel>.Fail(PostPassErrors.PostNotCurrent());
        if (!PostTagsContent.HasContent(subject.Post.Base))
            return Result<PostExtractionRunModel>.Fail(PostPassErrorTexts.NothingToExtract.ToError(AppErrorType.Validation));
        if (!subject.HasContentSourcesOn)
            return Result<PostExtractionRunModel>.Fail(ContentSourceCatalogConstants.TurnedOff());

        var hash = PostTagsContent.Hash(subject.Post.Base);

        if (await PostgresPostExtractionRepository.ReadTagsAsync(dataSource, postId, hash, cancellationToken) is not { } tags)
            return Result<PostExtractionRunModel>.Fail(PostPassErrorTexts.NotTagged.ToError(AppErrorType.Conflict));
        if (PostExtractionConstants.UseCaseFor(tags.SubjectType) is not { } useCase)
            return Result<PostExtractionRunModel>.Fail(PostPassErrorTexts.NotEventOrListing.ToError(AppErrorType.Validation));

        return Result<PostExtractionRunModel>.Ok(await ExtractAsync(subject, tags, useCase, hash, null, readAt, options.Value.Models, dryRun,
            cancellationToken));
    }

    /// <summary>Reads the time under the posts lock: every row queued by then shows in what is read after it.</summary>
    private async Task<DateTimeOffset> ReadSettledTimeAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.LockPostsAsync(transaction, ct);

        return clock.UtcNow;
    }

    /// <inheritdoc />
    public Task<Result<int>> BackfillAsync(PostExtractionBackfillRequest request, CancellationToken cancellationToken = default)
    {
        return BackfillCoreAsync(request, cancellationToken);
    }

    private async Task<Result<int>> BackfillCoreAsync(PostExtractionBackfillRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (backfillValidator.Check(request) is { } invalid)
            return Result<int>.Fail(invalid);
        if (!gate.IsEnabled)
            return Result<int>.Fail(PostPassErrorTexts.ExtractionUnavailable.ToError(AppErrorType.Conflict));

        var wanted = await gate.WantedAsync(cancellationToken);

        return Result<int>.Ok(await PostgresPostExtractionRepository.BackfillAsync(dataSource, wanted, request.SinceUtc?.ToUniversalTime(),
            request.Limit, clock.UtcNow, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<PostExtractionReportModel>> ReportAsync(DateTimeOffset? sinceUtc = null, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var since = (sinceUtc ?? now.AddDays(-7)).ToUniversalTime();

        if (reportValidator.Check(new PostReportWindow(sinceUtc)) is { } invalid)
            return Result<PostExtractionReportModel>.Fail(invalid);

        var counts = await PostgresPostExtractionRepository.CountAsync(dataSource, since, cancellationToken);
        if (services.GetService<IInferencesBroker>() is { } inferences)
        {
            IReadOnlyList<InferenceTotals>? totals =
                await inferences.TotalsAsync(since, now.AddSeconds(1), cancellationToken) is Result<IReadOnlyList<InferenceTotals>>.Success { Value: var all }
                    ? all : null;
            foreach (var useCase in PostExtractionConstants.UseCases)
            {
                var report = counts[useCase];
                if (totals is not null)
                {
                    var mine = totals.Where(total => total.UseCase == useCase).ToArray();
                    report = report with { Attempts = mine.Sum(total => total.Attempts), CostMicroUsd = mine.Sum(total => total.CostMicroUsd) };
                }
                if (await inferences.ListAsync(new InferenceQuery { UseCase = useCase, FromUtc = since, Limit = LatencySample }, cancellationToken)
                        is Result<IReadOnlyList<InferenceModel>>.Success { Value: var rows } && rows.Count > 0)
                {
                    var latencies = rows.Select(row => row.LatencyMs).Order().ToArray();
                    report = report with
                    {
                        LatencySample = latencies.Length, P95LatencyMs = latencies[Math.Max(0, (int)Math.Ceiling(latencies.Length * 0.95) - 1)],
                    };
                }
                counts[useCase] = report;
            }
        }

        return Result<PostExtractionReportModel>.Ok(new PostExtractionReportModel { SinceUtc = since, UseCases = counts });
    }

    /// <inheritdoc />
    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken = default)
    {
        // At the spend limit nothing is claimed: rows stay queued until the window resets.
        if (await budget.ReadAsync(cancellationToken) is { Status: BudgetStatus.Hard })
            return 0;

        var settings = options.Value;
        string owner = $"{Environment.MachineName}:{Environment.ProcessId}:{RandomNumberGenerator.GetHexString(32, lowercase: true)}";
        var claims = await PostgresPostWorkRepository.ClaimAsync(dataSource, PostExtractionConstants.UseCases, owner, clock.UtcNow,
            settings.LeaseDuration, settings.BatchSize, cancellationToken);
        foreach (var claim in claims)
        {
            using var scope = logger.BeginClaimScope(claim);

            try
            {
                // The rows before this one may have used up the batch's lease, and another worker may hold the row by now.
                if (!await RenewAsync(claim, cancellationToken))
                    continue;

                var subject = await PostgresPostTagsRepository.ReadSubjectAsync(dataSource, listingMaps, claim.PostId, cancellationToken);
                var hash = subject is null ? null : PostTagsContent.Hash(subject.Post.Base);
                var tags = hash is not null && hash.AsSpan().SequenceEqual(claim.ContentHash)
                    ? await PostgresPostExtractionRepository.ReadTagsAsync(dataSource, claim.PostId, hash, cancellationToken) : null;

                // A re-run's row needs only its subject type's tags; any other row needs a wanted pair.
                if (subject is not { IsCurrent: true, HasContentSourcesOn: true } || tags is null || !PostTagsContent.HasContent(subject.Post.Base)
                    || claim.RunId is not null && PostExtractionConstants.UseCaseFor(tags.SubjectType) != claim.Kind)
                {
                    await PostgresPostWorkRepository.SettleAsync(dataSource, claim, null, null, cancellationToken);
                    continue;
                }
                if (claim.RunId is null && await RemoveUnwantedAsync(claim, tags, cancellationToken))
                    continue;
                // A save, a backfill or a crash before the answer was stored queues a text that had its last invalid answer.
                if (await OpenRoutesAsync(subject, claim, cancellationToken) is not { } routes)
                {
                    await PostgresPostWorkRepository.SettleAsync(dataSource, claim, null, null, cancellationToken);
                    continue;
                }

                await ExtractAsync(subject, tags, claim.Kind, hash!, claim, readAt: null, routes, dryRun: false, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // The type and SQLSTATE only: a store error's own text may quote the post.
                LogExtractionFailed(claim.Kind, claim.PostId, ExceptionNames.NameOf(error));
                await PostgresPostWorkRepository.SettleAsync(dataSource, claim,
                    clock.UtcNow + PostgresPostWorkRepository.ToRetryDelay(claim.Attempts, settings.RetryDelay), error.GetType().Name,
                    cancellationToken);
            }
        }

        return claims.Count;
    }

    /// <summary>Removes a claimed row no pair wants now; false when one wants it again since the claim.</summary>
    private async Task<bool> RemoveUnwantedAsync(
        PostWorkClaim claim,
        ExtractionTags tags,
        CancellationToken ct)
    {
        async Task<bool> IsWantedAsync()
        {
            return PostExtractionDemand.Match(await gate.WantedAsync(ct), tags.SubjectType, tags.Domains) == claim.Kind;
        }

        if (await IsWantedAsync())
            return false;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // A backfill waits for the lock of each row it asks for: the pairs read under it hold until the row is gone.
        await PostgresPostWorkRepository.LockAsync(connection, transaction, claim, ct);

        if (await IsWantedAsync())
            return false;

        await PostgresPostWorkRepository.SettleAsync(connection, transaction, claim, null, null, ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    /// <summary>Lists the routes the row's text may still ask with this prompt and these models; null once given up.</summary>
    private Task<IReadOnlyList<string>?> OpenRoutesAsync(
        PostTagsSubject subject,
        PostWorkClaim claim,
        CancellationToken ct)
    {
        return InvalidAnswerLimit.GetOpenRoutesAsync(dataSource, services, claim, subject.Post.Revision,
            options.Value.Models,
            options.Value.PromptVersions.TryGetValue(claim.Kind, out var pinned) ? pinned : null, options.Value.MaxInvalidAnswers,
            output => IsReadable(claim.Kind, output), ct);
    }

    /// <summary>Extends a claim's lease by a whole one; false when the row is no longer this worker's.</summary>
    private Task<bool> RenewAsync(PostWorkClaim claim, CancellationToken ct)
    {
        return PostgresPostWorkRepository.RenewAsync(dataSource, claim, clock.UtcNow + options.Value.LeaseDuration, ct);
    }

    private static bool IsReadable(string useCase, string output)
    {
        return useCase == PostExtractionConstants.EventUseCase
            ? PostExtractionDefinitions.Parse<ExtractEventAnswer>(output) is not null
            : PostExtractionDefinitions.Parse<ExtractListingAnswer>(output) is not null;
    }

    /// <summary>Asks the routes and stores the checked answer; an operator's call has no claim and asks them all.</summary>
    private async Task<PostExtractionRunModel> ExtractAsync(
        PostTagsSubject subject,
        ExtractionTags tags,
        string useCase,
        byte[] hash,
        PostWorkClaim? claim,
        DateTimeOffset? readAt,
        IReadOnlyList<string> routes,
        bool dryRun,
        CancellationToken ct)
    {
        var post = subject.Post;
        var call = await CallAsync(subject, tags, useCase, claim, routes, ct);
        var final = call.Run is { Attempts.Count: > 0 } run ? run.Final : null;
        var model = new PostExtractionRunModel
        {
            PostId = post.Id, Revision = post.Revision, UseCase = useCase, Status = call.Status, Reason = call.Reason,
            InferenceId = final is not null && final.Id != Guid.Empty ? final.Id : null,
            Model = final is null ? null : $"{final.Provider}/{final.Model}",
            PromptVersion = final?.PromptVersion,
            IsFromCache = call.Run?.FromCache ?? false, CostMicroUsd = call.CostMicroUsd,
            Role = call.Answer?.Role, Answer = call.Answer?.Answer,
        };

        if (dryRun || call.IsRowLost)
            return model;

        int attempts = claim?.Attempts ?? 1;
        bool isLast = call.Status == ExtractionStatus.Done || claim is not null && await OpenRoutesAsync(subject, claim, ct) is null;
        var retry = isLast ? (DateTimeOffset?)null
            : clock.UtcNow + PostgresPostWorkRepository.ToRetryDelay(attempts, options.Value.RetryDelay);
        var (isStored, revised) = await posts.WriteExtractionAsync(new PostExtractionRecord(post.Id, hash, useCase, post.Revision,
            call.Status, call.Reason, model.PromptVersion, final?.PromptHash, model.InferenceId, model.Model, call.Answer, attempts, retry, claim,
            readAt, model.CostMicroUsd), ct);

        return model with { IsStored = isStored, NewRevision = revised };
    }

    private async Task<CallResult> CallAsync(
        PostTagsSubject subject,
        ExtractionTags tags,
        string useCase,
        PostWorkClaim? claim,
        IReadOnlyList<string> routes,
        CancellationToken ct)
    {
        if (services.GetService<IAiRunner>() is not { } runner || services.GetService<IPromptsBroker>() is not { } prompts)
            return CallResult.Unavailable(AiFailureReasonType.AiUnavailable);

        var settings = options.Value;

        if (settings.Models.Length == 0)
            return CallResult.Unavailable(AiFailureReasonType.NoModel);

        // The guard may have turned hard since the batch was claimed; a soft one keeps only the last route, if the text may ask it.
        var spend = await budget.ReadAsync(ct);
        string[] askable = [.. spend.Routes(settings.Models).Intersect(routes)];

        if (spend.Status == BudgetStatus.Hard || askable.Length == 0)
            return CallResult.Unavailable(AiFailureReasonType.BudgetExhausted);
        if (await prompts.GetUseCaseAsync(useCase, ct) is not Result<UseCaseModel>.Success { Value: var registered })
            return CallResult.Unavailable(AiFailureReasonType.UseCaseMissing);
        if (!IsCompatible(registered))
            return CallResult.Unavailable(AiFailureReasonType.UseCaseIncompatible);

        var post = subject.Post;
        var request = new AiRunRequest
        {
            UseCase = useCase,
            Subject = $"{PostTagsConstants.SubjectPrefix}{post.Id:D}@{post.Revision}",
            Version = settings.PromptVersions.TryGetValue(useCase, out var pinned) ? pinned : null,
            Variables = PostExtractionContent.VariablesFor(useCase, post.Base, listingMaps, SourceCategory(subject), tags, settings.MaxTextChars,
                post.FirstSeenAtUtc, useCase == PostExtractionConstants.ListingUseCase ? await sections.NameAsync(subject, ct) : null),
            // The answer's parse maps an out-of-list value to its fallback and flags it (AnswerNormalizer).
            CheckEnums = false,
        };
        var corpus = PostExtractionContent.Corpus(post.Base, listingMaps, settings.MaxTextChars);
        // Calls in other passes count against the limit too, so this one holds its cost before it asks.
        using var reservation = await budget.ReserveAsync(useCase, ct);
        if (reservation is null)
            return CallResult.Unavailable(AiFailureReasonType.BudgetExhausted);
        // The wait for room may have outlasted the lease, and another worker may hold the row by now.
        if (claim is not null && !await RenewAsync(claim, ct))
            return CallResult.Unavailable(AiFailureReasonType.BudgetExhausted) with { IsRowLost = true };

        var asked = await ModelRoutes.AskAsync(runner, request, askable, output => IsReadable(useCase, output),
            async () => claim is null || await RenewAsync(claim, ct), ct);
        reservation.Settle(asked.CostMicroUsd);

        return Read(asked, useCase, corpus, tags);
    }

    private static CallResult Read(
        ModelRoutesResult asked,
        string useCase,
        ExtractionCorpus corpus,
        ExtractionTags tags)
    {
        if (asked.Run is not { } run)
            return CallResult.Unavailable(AiFailureReasonType.PromptUnavailable);
        if (run.Outcome != AiOutcome.Succeeded)
        {
            var reason = AiFailureReasons.Of(run);
            return new(reason is AiFailureReasonType.NotConfigured or AiFailureReasonType.Unauthorized ? ExtractionStatus.Unavailable : ExtractionStatus.Failed,
                AiFailureReasons.Text(reason), run, null, asked.CostMicroUsd);
        }

        ValidatedExtraction? answer = useCase == PostExtractionConstants.EventUseCase
            ? PostExtractionDefinitions.Parse<ExtractEventAnswer>(run.Output) is { } parsedEvent
                ? PostExtractionValidation.ValidateEvent(parsedEvent, corpus, tags) : null
            : PostExtractionDefinitions.Parse<ExtractListingAnswer>(run.Output) is { } parsedListing
                ? PostExtractionValidation.ValidateListing(parsedListing, corpus, tags) : null;
        return answer is null
            ? new(ExtractionStatus.Failed, AiFailureReasons.Text(AiFailureReasonType.AnswerInvalid), run, null, asked.CostMicroUsd)
            : new(ExtractionStatus.Done, null, run, answer, asked.CostMicroUsd);
    }

    /// <summary>Whether the registered use case keeps versions and outputs and uses the code's schema.</summary>
    internal static bool IsCompatible(UseCaseModel useCase)
    {
        if (useCase is not { PromptMode: PromptMode.Versioned, KeepOutputs: true, OutputSchema: { } schema }
            || PostExtractionDefinitions.OutputSchema(useCase.Key) is not { } expected)
            return false;

        try
        {
            var stored = JsonNode.Parse(schema);
            var current = JsonNode.Parse(expected);

            if (JsonNode.DeepEquals(stored, current))
                return true;
            if (current?["properties"] is not JsonObject properties
                || stored?["properties"] is not JsonObject storedProperties)
                return false;

            if (useCase.Key == PostExtractionConstants.EventUseCase)
            {
                foreach (var field in new[] { "languages", "fieldEvidence" })
                    if (!storedProperties.ContainsKey(field))
                        properties.Remove(field);
            }
            else if (useCase.Key == PostExtractionConstants.ListingUseCase)
            {
                // A host with the earlier registry keeps processing until it registers the expanded schema.
                if (!storedProperties.ContainsKey("space"))
                    properties.Remove("space");
                if (storedProperties["price"] is JsonObject storedPriceSchema
                    && storedPriceSchema["properties"] is JsonObject storedPrice && !storedPrice.ContainsKey("basisType"))
                    (properties["price"]?["properties"] as JsonObject)?.Remove("basisType");
                if (storedProperties["propertyType"] is JsonObject storedKindSchema && storedKindSchema["enum"] is JsonArray storedKinds
                    && properties["propertyType"]?["enum"] is JsonArray kinds)
                {
                    var basement = JsonValue.Create("basement");
                    if (!storedKinds.Any(kind => JsonNode.DeepEquals(kind, basement)))
                        kinds.Remove(kinds.Single(kind => JsonNode.DeepEquals(kind, basement)));
                }
            }

            return JsonNode.DeepEquals(stored, current);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? SourceCategory(PostTagsSubject subject)
    {
        return subject.Post.Base.SourceTags.Count > 0 ? string.Join(" › ", subject.Post.Base.SourceTags.Take(5)) : subject.Section;
    }

    private sealed record CallResult(
        ExtractionStatus Status,
        string? Reason,
        AiRunModel? Run,
        ValidatedExtraction? Answer,
        long CostMicroUsd)
    {
        /// <summary>Gets whether another worker took the row before the call, so nothing is asked or stored.</summary>
        internal bool IsRowLost { get; init; }

        internal static CallResult Unavailable(AiFailureReasonType reason)
        {
            return new(ExtractionStatus.Unavailable, AiFailureReasons.Text(reason), null, null, 0);
        }
    }

    [LoggerMessage(EventId = 1405, Level = LogLevel.Error,
        Message = "Post extraction {UseCaseKey} failed for post {PostId} ({ExceptionType}); it retries later")]
    private partial void LogExtractionFailed(
        string useCaseKey,
        Guid postId,
        string exceptionType);
}
