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
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Tags posts through the shared AI runner and stores each answer per title-and-text hash.</summary>
internal sealed partial class PostTagsBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    ModulePostBroker posts,
    ListingFieldMaps listingMaps,
    IOptions<PostTagsOptions> options,
    IProcessingBudget budget,
    IServiceProvider services,
    IUtcClock clock,
    IValidator<PostTagsBackfillRequest> backfillValidator,
    IValidator<PostReportWindow> reportValidator,
    ILogger<PostTagsBroker> logger) : IPostTagsBroker
{
    private const int LatencySample = 1000;

    private (IReadOnlySet<string> Keys, string Rendered)? _taxonomy;

    /// <inheritdoc />
    public async Task<Result<PostTagsRunModel>> RunAsync(
        Guid postId,
        bool dryRun = false,
        CancellationToken cancellationToken = default)
    {
        if (services.GetService<IAiRunner>() is null)
            return Result<PostTagsRunModel>.Fail(PostPassErrors.AiRunnerMissing());
        if (await budget.ReadAsync(cancellationToken) is { Status: BudgetStatus.Hard } exhausted)
            return Result<PostTagsRunModel>.Fail(exhausted.Refusal());

        var subject = await PostgresPostTagsRepository.ReadSubjectAsync(dataSource, listingMaps, postId, cancellationToken);

        if (subject is null || !subject.IsCurrent)
            return Result<PostTagsRunModel>.Fail(PostPassErrors.PostNotCurrent());
        if (!PostTagsContent.HasContent(subject.Post.Base))
            return Result<PostTagsRunModel>.Fail(PostPassErrorTexts.NothingToTag.ToError(AppErrorType.Validation));
        if (!subject.HasContentSourcesOn)
            return Result<PostTagsRunModel>.Fail(ContentSourceCatalogConstants.TurnedOff());

        return Result<PostTagsRunModel>.Ok(await TagAsync(subject, null, options.Value.Models, dryRun, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<int>> BackfillAsync(PostTagsBackfillRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (backfillValidator.Check(request) is { } invalid)
            return Result<int>.Fail(invalid);

        return Result<int>.Ok(await PostgresPostTagsRepository.BackfillAsync(dataSource, request.SinceUtc?.ToUniversalTime(), request.Limit,
            request.ContentSourceId, clock.UtcNow, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<PostTagsReportModel>> ReportAsync(DateTimeOffset? sinceUtc = null, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var since = (sinceUtc ?? now.AddDays(-7)).ToUniversalTime();

        if (reportValidator.Check(new PostReportWindow(sinceUtc)) is { } invalid)
            return Result<PostTagsReportModel>.Fail(invalid);

        var report = await PostgresPostTagsRepository.CountAsync(dataSource, since, cancellationToken);
        var (models, p95, sampled) = await InferenceStatsAsync(since, now, cancellationToken);

        return Result<PostTagsReportModel>.Ok(report with
        {
            Models = models, Attempts = models?.Sum(model => model.Attempts), CostMicroUsd = models?.Sum(model => model.CostMicroUsd),
            P95LatencyMs = p95, LatencySample = sampled,
        });
    }

    /// <summary>Reads the use case's attempts and cost per model and its p95 latency; null with no inference log.</summary>
    private async Task<(IReadOnlyList<PostTagsModelCost>? Models, long? P95, int Sampled)> InferenceStatsAsync(
        DateTimeOffset since,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (services.GetService<IInferencesBroker>() is not { } inferences)
            return (null, null, 0);

        IReadOnlyList<PostTagsModelCost>? models = null;
        if (await inferences.TotalsAsync(since, now.AddSeconds(1), ct) is Result<IReadOnlyList<InferenceTotals>>.Success { Value: var totals })
            models = [.. totals.Where(total => total.UseCase == PostTagsConstants.UseCase)
                .Select(total => new PostTagsModelCost
                {
                    Model = $"{total.Provider}/{total.Model}", Attempts = total.Attempts, CostMicroUsd = total.CostMicroUsd,
                })
                .OrderByDescending(model => model.CostMicroUsd).ThenBy(model => model.Model, StringComparer.Ordinal)];
        long? p95 = null;
        int sampled = 0;
        if (await inferences.ListAsync(new InferenceQuery { UseCase = PostTagsConstants.UseCase, FromUtc = since, Limit = LatencySample },
                ct) is Result<IReadOnlyList<InferenceModel>>.Success { Value: var rows } && rows.Count > 0)
        {
            var latencies = rows.Select(row => row.LatencyMs).Order().ToArray();
            sampled = latencies.Length;
            p95 = latencies[Math.Max(0, (int)Math.Ceiling(latencies.Length * 0.95) - 1)];
        }

        return (models, p95, sampled);
    }

    /// <inheritdoc />
    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken = default)
    {
        // At the spend limit nothing is claimed: the rows stay queued with their leases untouched until the window resets.
        if (await budget.ReadAsync(cancellationToken) is { Status: BudgetStatus.Hard })
            return 0;

        var settings = options.Value;
        string owner = $"{Environment.MachineName}:{Environment.ProcessId}:{RandomNumberGenerator.GetHexString(32, lowercase: true)}";
        var claims = await PostgresPostWorkRepository.ClaimAsync(dataSource, [PostTagsConstants.WorkKind], owner, clock.UtcNow,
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

                // Read now, not at queue time: a source turned off since stops its queued rows.
                if (subject is null || !subject.IsCurrent || !subject.HasContentSourcesOn || !PostTagsContent.HasContent(subject.Post.Base)
                    || await IsAnsweredAsync(subject, claim, cancellationToken))
                {
                    await PostgresPostWorkRepository.SettleAsync(dataSource, claim, null, null, cancellationToken);
                    continue;
                }
                // Section-implied tags are written in code, with no model call, unless an operator named the post.
                if (!claim.IsExplicit && await posts.ApplyImpliedTagsAsync(claim.PostId, cancellationToken))
                {
                    await PostgresPostWorkRepository.SettleAsync(dataSource, claim, null, null, cancellationToken);
                    continue;
                }
                // A save, a backfill or a crash before the answer was stored queues a text that had its last invalid answer.
                if (await OpenRoutesAsync(subject, claim, cancellationToken) is not { } routes)
                {
                    await PostgresPostWorkRepository.SettleAsync(dataSource, claim, null, null, cancellationToken);
                    continue;
                }

                await TagAsync(subject, claim, routes, dryRun: false, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // The type and SQLSTATE only: a store error's own text may quote the post.
                LogTaggingFailed(claim.PostId, ExceptionNames.NameOf(error));
                await PostgresPostWorkRepository.SettleAsync(dataSource, claim,
                    clock.UtcNow + PostgresPostWorkRepository.ToRetryDelay(claim.Attempts, settings.RetryDelay), error.GetType().Name,
                    cancellationToken);
            }
        }

        return claims.Count;
    }

    /// <summary>Whether a row no operator asked for waits on content that has its answer, such as a text set back.</summary>
    private async Task<bool> IsAnsweredAsync(
        PostTagsSubject subject,
        PostWorkClaim claim,
        CancellationToken ct)
    {
        return claim is { RunId: null, IsExplicit: false }
            && await PostgresPostTagsRepository.HasDoneAnswerAsync(dataSource, claim.PostId, PostTagsContent.Hash(subject.Post.Base), ct);
    }

    /// <summary>Lists the routes the row's text may still ask with this prompt and these models; null once given up.</summary>
    private Task<IReadOnlyList<string>?> OpenRoutesAsync(
        PostTagsSubject subject,
        PostWorkClaim claim,
        CancellationToken ct)
    {
        return InvalidAnswerLimit.GetOpenRoutesAsync(dataSource, services, claim, subject.Post.Revision, options.Value.Models, options.Value.PromptVersion,
            options.Value.MaxInvalidAnswers, IsReadable, ct);
    }

    /// <summary>Extends a claim's lease by a whole one; false when the row is no longer this worker's.</summary>
    private Task<bool> RenewAsync(PostWorkClaim claim, CancellationToken ct)
    {
        return PostgresPostWorkRepository.RenewAsync(dataSource, claim, clock.UtcNow + options.Value.LeaseDuration, ct);
    }

    private static bool IsReadable(string output)
    {
        return PostTagsDefinition.Parse(output) is not null;
    }

    /// <summary>Asks the routes and stores the answer; an operator's direct call has no claim and asks them all.</summary>
    private async Task<PostTagsRunModel> TagAsync(
        PostTagsSubject subject,
        PostWorkClaim? claim,
        IReadOnlyList<string> routes,
        bool dryRun,
        CancellationToken ct)
    {
        var post = subject.Post;
        var hash = PostTagsContent.Hash(post.Base);
        var call = await CallAsync(subject, claim, routes, ct);
        var model = new PostTagsRunModel
        {
            PostId = post.Id, Revision = post.Revision, Status = call.Status, Reason = call.Reason,
            InferenceId = call.Run is { Attempts.Count: > 0 } inferred && inferred.Final.Id != Guid.Empty ? inferred.Final.Id : null,
            Model = call.Run is { Attempts.Count: > 0 } run ? $"{run.Final.Provider}/{run.Final.Model}" : null,
            PromptVersion = call.Run is { Attempts.Count: > 0 } versioned ? versioned.Final.PromptVersion : null,
            IsFromCache = call.Run?.FromCache ?? false, CostMicroUsd = call.CostMicroUsd,
            Answer = call.Tags is null ? null : PostgresPostTagsRepository.ToJsonElement(call.Tags),
        };

        if (dryRun || call.IsRowLost)
            return model;

        bool isLast = call.Status == ExtractionStatus.Done || claim is not null && await OpenRoutesAsync(subject, claim, ct) is null;
        var retry = isLast ? (DateTimeOffset?)null
            : clock.UtcNow + PostgresPostWorkRepository.ToRetryDelay(claim?.Attempts ?? 1, options.Value.RetryDelay);
        var write = await posts.WriteTagsAsync(new PostTagsRecord(post.Id, hash, post.Revision, call.Status, call.Reason,
            model.PromptVersion, call.Run is { Attempts.Count: > 0 } hashed ? hashed.Final.PromptHash : null, model.InferenceId, model.Model,
            call.Tags, retry, claim), ct);

        return model with { IsStored = write.IsStored, NewRevision = write.NewRevision };
    }

    private async Task<CallResult> CallAsync(
        PostTagsSubject subject,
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
        if (await prompts.GetUseCaseAsync(PostTagsConstants.UseCase, ct) is not Result<UseCaseModel>.Success { Value: var useCase })
            return CallResult.Unavailable(AiFailureReasonType.UseCaseMissing);
        if (!IsCompatible(useCase))
            return CallResult.Unavailable(AiFailureReasonType.UseCaseIncompatible);

        _taxonomy ??= await PostgresPostTagsRepository.ReadTaxonomyAsync(dataSource, ct);
        var post = subject.Post;
        var request = new AiRunRequest
        {
            UseCase = PostTagsConstants.UseCase,
            Subject = $"{PostTagsConstants.SubjectPrefix}{post.Id:D}@{post.Revision}",
            Version = settings.PromptVersion,
            Variables = PostTagsContent.Variables(post.Base, SourceCategory(subject), _taxonomy.Value.Rendered, settings.MaxTextChars,
                post.FirstSeenAtUtc),
            // The answer's parse maps an out-of-list value to its fallback and flags it (AnswerNormalizer).
            CheckEnums = false,
        };
        // Calls in other passes count against the limit too, so this one holds its cost before it asks.
        using var reservation = await budget.ReserveAsync(PostTagsConstants.UseCase, ct);
        if (reservation is null)
            return CallResult.Unavailable(AiFailureReasonType.BudgetExhausted);
        // The wait for room may have outlasted the lease, and another worker may hold the row by now.
        if (claim is not null && !await RenewAsync(claim, ct))
            return CallResult.Unavailable(AiFailureReasonType.BudgetExhausted) with { IsRowLost = true };

        var asked = await ModelRoutes.AskAsync(runner, request, askable, IsReadable,
            async () => claim is null || await RenewAsync(claim, ct), ct);
        reservation.Settle(asked.CostMicroUsd);

        return Read(asked, _taxonomy.Value.Keys);
    }

    private static CallResult Read(ModelRoutesResult asked, IReadOnlySet<string> nodes)
    {
        if (asked.Run is not { } run)
            return CallResult.Unavailable(AiFailureReasonType.PromptUnavailable);
        if (run.Outcome != AiOutcome.Succeeded)
        {
            var reason = AiFailureReasons.Of(run);
            return new(reason is AiFailureReasonType.NotConfigured or AiFailureReasonType.Unauthorized ? ExtractionStatus.Unavailable : ExtractionStatus.Failed,
                AiFailureReasons.Text(reason), run, null, asked.CostMicroUsd);
        }

        return PostTagsDefinition.Parse(run.Output) is { } answer
            ? new(ExtractionStatus.Done, null, run, PostTagsValidation.Validate(answer, nodes), asked.CostMicroUsd)
            : new(ExtractionStatus.Failed, AiFailureReasons.Text(AiFailureReasonType.AnswerInvalid), run, null, asked.CostMicroUsd);
    }

    /// <summary>Whether the registered use case keeps versions and outputs and uses the code's schema.</summary>
    internal static bool IsCompatible(UseCaseModel useCase)
    {
        if (useCase is not { PromptMode: PromptMode.Versioned, KeepOutputs: true, OutputSchema: { } schema })
            return false;

        try
        {
            return JsonNode.DeepEquals(JsonNode.Parse(schema), JsonNode.Parse(PostTagsDefinition.OutputSchema));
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
        ValidatedPostTags? Tags,
        long CostMicroUsd)
    {
        /// <summary>Gets whether another worker took the row before the call, so nothing is asked or stored.</summary>
        internal bool IsRowLost { get; init; }

        internal static CallResult Unavailable(AiFailureReasonType reason)
        {
            return new(ExtractionStatus.Unavailable, AiFailureReasons.Text(reason), null, null, 0);
        }
    }

    [LoggerMessage(EventId = 1406, Level = LogLevel.Error, Message = "Post tagging failed for post {PostId} ({ExceptionType}); it retries later")]
    private partial void LogTaggingFailed(Guid postId, string exceptionType);
}
