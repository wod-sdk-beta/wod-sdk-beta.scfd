using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Ai.Inferences;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Extracts tagged posts through the shared AI runner and stores each checked answer per post, content and use case.</summary>
internal sealed class PostExtractionBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    PostExtractionGate gate,
    PostSections sections,
    ListingFieldMaps listingMaps,
    ModulePostBroker posts,
    IOptions<PostExtractionOptions> options,
    IProcessingBudget budget,
    IServiceProvider services,
    TimeProvider time,
    ILogger<PostExtractionBroker> logger) : IPostExtractionBroker
{
    private const int MaxBackfill = 100_000;
    private const int LatencySample = 1000;
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromDays(1);

    /// <inheritdoc />
    public async Task<Result<PostExtractionRunModel>> RunAsync(Guid postId, bool dryRun = false, CancellationToken cancellationToken = default)
    {
        if (services.GetService<IAiRunner>() is null)
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.Conflict("The shared AI runner is not composed in this host."));
        if (await budget.ReadAsync(cancellationToken) is { Status: BudgetStatus.Hard } exhausted)
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.Conflict(exhausted.RefusalMessage()));

        var subject = await PostgresPostTagsRepository.ReadSubjectAsync(dataSource, listingMaps, postId, cancellationToken);

        if (subject is null || !subject.IsCurrent)
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.NotFound("Post not found, or merged or purged."));
        if (!subject.IsExplicit)
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.Forbidden("A source supplying the post's title or text has model processing off."));
        if (!PostTagsContent.HasContent(subject.Post.Base))
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.Validation("The post has no title or text to extract."));

        var hash = PostTagsContent.Hash(subject.Post.Base);

        if (await PostgresPostExtractionRepository.ReadTagsAsync(dataSource, postId, hash, cancellationToken) is not { } tags)
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.Conflict("Tag the post first: its current title and text have no done post-tags answer."));
        if (PostExtractionConstants.UseCaseFor(tags.SubjectType) is not { } useCase)
            return Result<PostExtractionRunModel>.Fail(AppErrorFactory.Validation("The post's tags name neither an event nor a listing."));

        return Result<PostExtractionRunModel>.Ok(await ExtractAsync(subject, tags, useCase, hash, attempts: 1, dryRun, null, cancellationToken));
    }

    /// <inheritdoc />
    public Task<Result<int>> BackfillAsync(PostExtractionBackfillRequest request, CancellationToken cancellationToken = default) =>
        BackfillCoreAsync(request, cancellationToken);

    private async Task<Result<int>> BackfillCoreAsync(PostExtractionBackfillRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Limit is < 1 or > MaxBackfill)
            return Result<int>.Fail(AppErrorFactory.Validation($"The limit must be between 1 and {MaxBackfill}."));
        if (!gate.IsEnabled)
            return Result<int>.Fail(AppErrorFactory.Conflict("Extraction needs the shared AI runner and a demand source in this host."));

        var wanted = await gate.WantedAsync(cancellationToken);

        return Result<int>.Ok(await PostgresPostExtractionRepository.BackfillAsync(dataSource, wanted, request.SinceUtc?.ToUniversalTime(),
            request.Limit, time.GetUtcNow(), cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<PostExtractionReportModel>> ReportAsync(DateTimeOffset? sinceUtc = null, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var since = (sinceUtc ?? now.AddDays(-7)).ToUniversalTime();

        if (since >= now)
            return Result<PostExtractionReportModel>.Fail(AppErrorFactory.Validation("The report must start before now."));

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
        // At the spend limit nothing is claimed: the rows stay queued with their leases untouched until the window resets.
        if (await budget.ReadAsync(cancellationToken) is { Status: BudgetStatus.Hard })
            return 0;

        var settings = options.Value;
        string owner = $"{Environment.MachineName}:{Environment.ProcessId}:{RandomNumberGenerator.GetHexString(32, lowercase: true)}";
        var claims = await PostgresPostExtractionRepository.ClaimAsync(dataSource, owner, time.GetUtcNow(), settings.LeaseDuration,
            settings.BatchSize, cancellationToken);

        if (claims.Count == 0)
            return 0;

        var wanted = await gate.WantedAsync(cancellationToken);
        foreach (var claim in claims)
        {
            try
            {
                var subject = await PostgresPostTagsRepository.ReadSubjectAsync(dataSource, listingMaps, claim.PostId, cancellationToken);
                var hash = subject is null ? null : PostTagsContent.Hash(subject.Post.Base);
                var tags = hash is not null && hash.AsSpan().SequenceEqual(claim.ContentHash)
                    ? await PostgresPostExtractionRepository.ReadTagsAsync(dataSource, claim.PostId, hash, cancellationToken) : null;

                // The mode is read now: auto for any row, any mode but off for a row an operator named. A re-run's row
                // was chosen for its use case already; it needs only tags of the use case's subject type, not the demand.
                // Any other row needs a pair wanted in the post's own container or in every one.
                if (subject is not { IsCurrent: true } || !subject.IsAllowed(claim.IsExplicit) || tags is null || !PostTagsContent.HasContent(subject.Post.Base)
                    || (claim.RunId is null
                        ? PostExtractionDemand.Match(wanted, tags.SubjectType, tags.Domains)
                        : PostExtractionConstants.UseCaseFor(tags.SubjectType)) != claim.UseCase)
                {
                    await PostgresPostExtractionRepository.DropAsync(dataSource, claim, cancellationToken);
                    continue;
                }

                await ExtractAsync(subject, tags, claim.UseCase, hash!, claim.Attempts, dryRun: false, claim.RunId, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(error, "Post extraction {UseCase} failed for post {PostId}; it retries after its lease", claim.UseCase, claim.PostId);
            }
        }

        return claims.Count;
    }

    private async Task<PostExtractionRunModel> ExtractAsync(PostTagsSubject subject, ExtractionTags tags, string useCase, byte[] hash, int attempts,
        bool dryRun, Guid? runId, CancellationToken ct)
    {
        var post = subject.Post;
        var call = await CallAsync(subject, tags, useCase, ct);
        var final = call.Run is { Attempts.Count: > 0 } run ? run.Final : null;
        var model = new PostExtractionRunModel
        {
            PostId = post.Id, Revision = post.Revision, UseCase = useCase, Status = call.Status, Reason = call.Reason,
            InferenceId = final is not null && final.Id != Guid.Empty ? final.Id : null,
            Model = final is null ? null : $"{final.Provider}/{final.Model}",
            PromptVersion = final?.PromptVersion,
            IsFromCache = call.Run?.FromCache ?? false, CostMicroUsd = call.Run is { FromCache: false } paid ? paid.CostMicroUsd : 0,
            Role = call.Answer?.Role, Answer = call.Answer?.Answer,
        };

        if (dryRun)
            return model;

        var retry = call.Status == ExtractionStatus.Done ? (DateTimeOffset?)null
            : time.GetUtcNow() + TimeSpan.FromTicks(Math.Min(MaxRetryDelay.Ticks, options.Value.RetryDelay.Ticks * Math.Max(1, attempts)));
        var revised = await posts.WriteExtractionAsync(new PostExtractionRecord(post.Id, hash, useCase, post.Revision,
            call.Status, call.Reason, model.PromptVersion, final?.PromptHash, model.InferenceId, model.Model, call.Answer, attempts, retry, runId,
            model.CostMicroUsd),
            queueSubjects: services.GetService<SubjectGate>()?.IsEnabled == true, ct);

        return model with { IsStored = true, NewRevision = revised };
    }

    private async Task<CallResult> CallAsync(PostTagsSubject subject, ExtractionTags tags, string useCase, CancellationToken ct)
    {
        if (services.GetService<IAiRunner>() is not { } runner || services.GetService<IPromptsBroker>() is not { } prompts)
            return CallResult.Unavailable(AiFailureReasonType.AiUnavailable);

        var settings = options.Value;

        if (settings.Models.Length == 0)
            return CallResult.Unavailable(AiFailureReasonType.NoModel);

        // The guard may have turned hard since the batch was claimed; a soft one keeps only the last route.
        var spend = await budget.ReadAsync(ct);

        if (spend.Status == BudgetStatus.Hard)
            return CallResult.Unavailable(AiFailureReasonType.BudgetExhausted);
        if (await prompts.GetUseCaseAsync(useCase, ct) is not Result<UseCaseModel>.Success { Value: var registered })
            return CallResult.Unavailable(AiFailureReasonType.UseCaseMissing);
        if (!IsCompatible(registered))
            return CallResult.Unavailable(AiFailureReasonType.UseCaseIncompatible);

        var post = subject.Post;
        var response = await runner.RunAsync(new AiRunRequest
        {
            UseCase = useCase,
            Subject = $"{PostTagsConstants.SubjectPrefix}{post.Id:D}@{post.Revision}",
            Version = settings.PromptVersions.TryGetValue(useCase, out var pinned) ? pinned : null,
            Models = spend.Routes(settings.Models),
            Variables = PostExtractionContent.VariablesFor(useCase, post.Base, listingMaps, SourceCategory(subject), tags, settings.MaxTextChars,
                post.FirstSeenAtUtc, useCase == PostExtractionConstants.ListingUseCase ? await sections.NameAsync(subject, ct) : null),
            // The answer's parse maps an out-of-list value to its fallback and flags it (AnswerNormalizer).
            CheckEnums = false,
        }, ct);

        if (response is not Result<AiRunModel>.Success { Value: var run })
            return CallResult.Unavailable(AiFailureReasonType.PromptUnavailable);
        if (run.Outcome != AiOutcome.Succeeded)
        {
            var reason = AiFailureReasons.Of(run);
            return new(reason is AiFailureReasonType.NotConfigured or AiFailureReasonType.Unauthorized ? ExtractionStatus.Unavailable : ExtractionStatus.Failed,
                AiFailureReasons.Text(reason), run, null);
        }

        var corpus = PostExtractionContent.Corpus(post.Base, listingMaps, settings.MaxTextChars);
        ValidatedExtraction? answer = useCase == PostExtractionConstants.EventUseCase
            ? PostExtractionDefinitions.Parse<ExtractEventAnswer>(run.Output) is { } parsedEvent
                ? PostExtractionValidation.ValidateEvent(parsedEvent, corpus, tags) : null
            : PostExtractionDefinitions.Parse<ExtractListingAnswer>(run.Output) is { } parsedListing
                ? PostExtractionValidation.ValidateListing(parsedListing, corpus, tags) : null;
        return answer is null ? new(ExtractionStatus.Failed, AiFailureReasons.Text(AiFailureReasonType.AnswerInvalid), run, null) : new(ExtractionStatus.Done, null, run, answer);
    }

    /// <summary>Whether the registered use case keeps versions and outputs and answers with the code's schema.</summary>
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
                // A host with the earlier registry can keep processing its existing prompts until it registers the expanded schema.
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

    private static string? SourceCategory(PostTagsSubject subject) =>
        subject.Post.Base.SourceTags.Count > 0 ? string.Join(" › ", subject.Post.Base.SourceTags.Take(5)) : subject.Section;

    private sealed record CallResult(ExtractionStatus Status, string? Reason, AiRunModel? Run, ValidatedExtraction? Answer)
    {
        internal static CallResult Unavailable(AiFailureReasonType reason) => new(ExtractionStatus.Unavailable, AiFailureReasons.Text(reason), null, null);
    }
}
