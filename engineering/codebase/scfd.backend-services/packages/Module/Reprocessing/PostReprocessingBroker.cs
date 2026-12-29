using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Evals;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Queues re-runs through the passes' work queue, reads their progress and fills eval sets.</summary>
internal sealed partial class PostReprocessingBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    PostTagsGate tagging,
    PostExtractionGate extraction,
    IOptions<PostTagsOptions> tagOptions,
    IOptions<PostExtractionOptions> extractionOptions,
    IProcessingBudget budget,
    IServiceProvider services,
    IUtcClock clock) : IPostReprocessingBroker
{
    private const int CostSample = 500;
    private static readonly TimeSpan CostWindow = TimeSpan.FromDays(30);

    /// <inheritdoc />
    public async Task<Result<PostRerunModel>> RerunAsync(PostRerunRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (services.GetService<IAiRunner>() is null)
            return Result<PostRerunModel>.Fail(AppErrorFactory.Conflict("The shared AI runner is not composed in this host."));
        if (Validate(request) is { } invalid)
            return Result<PostRerunModel>.Fail(invalid);

        var useCases = request.UseCases.Count == 0 ? PostReprocessingConstants.UseCases
            : PostReprocessingConstants.UseCases.Where(request.UseCases.Contains).ToArray();

        if (useCases.Contains(PostTagsConstants.UseCase) && !tagging.IsEnabled)
            return Result<PostRerunModel>.Fail(AppErrorFactory.Conflict(
                $"Tagging is off in this host: set {PostTagsConstants.SectionName}:Enabled before re-running post-tags."));

        var scope = new RerunScope(request.PostIds.Count > 0 ? [.. request.PostIds.Distinct()] : null,
            request.ContentSourceIds.Count > 0 ? [.. request.ContentSourceIds.Distinct()] : null, request.SinceUtc?.ToUniversalTime(), request.PromptBefore);
        var wanted = await extraction.WantedAsync(cancellationToken);
        var now = clock.UtcNow;
        var runId = Guid.CreateVersion7(now);
        var counts = new SortedDictionary<string, PostRerunCounts>(StringComparer.Ordinal);

        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            string? by = string.IsNullOrWhiteSpace(request.RequestedBy) ? null : TextExtensions.Cut(request.RequestedBy.Trim(), 100);
            await PostgresReprocessingRepository.InsertRunAsync(connection, transaction, runId, useCases, scope, by, now, cancellationToken);
            var found = new Dictionary<string, IReadOnlyList<ScopedPost>>(StringComparer.Ordinal);
            foreach (var useCase in useCases)
                found[useCase] = await PostgresReprocessingRepository.FindAsync(connection, transaction, scope, useCase, wanted, cancellationToken);
            // Taken after the reading, which takes seconds on a big pool: every post write waits for this lock.
            await connection.LockPostsAsync(transaction, cancellationToken);
            // Tags first: an extraction of the same run leaves out the posts queued for tags, whose extraction follows them.
            var tagged = new HashSet<Guid>();
            foreach (var useCase in useCases)
            {
                (counts[useCase], var queued) = await PostgresReprocessingRepository.QueueAsync(connection, transaction, runId, scope, useCase,
                    [.. found[useCase].Where(post => !tagged.Contains(post.PostId))], now, cancellationToken);
                if (useCase == PostTagsConstants.UseCase)
                    tagged.UnionWith(queued);
            }
            await PostgresReprocessingRepository.SaveCountsAsync(connection, transaction, runId, counts, cancellationToken);
            // A dry run takes the same path and rolls it back, so its counts are exactly what a run would queue.
            if (request.IsDryRun)
                await transaction.RollbackAsync(cancellationToken);
            else
                await transaction.CommitAsync(cancellationToken);
        }

        foreach (var useCase in useCases)
            counts[useCase] = await EstimateAsync(useCase, counts[useCase], now, cancellationToken);
        var estimates = counts.Values.Select(count => count.EstimatedCostMicroUsd).OfType<long>().ToArray();

        return Result<PostRerunModel>.Ok(new PostRerunModel
        {
            RunId = request.IsDryRun ? null : runId, IsDryRun = request.IsDryRun, Scope = scope.Name, UseCases = useCases,
            Queued = counts.Values.Sum(count => count.Queued), Skipped = counts.Values.Sum(count => count.Skipped),
            Refused = counts.Values.Sum(count => count.Refused), EstimatedCostMicroUsd = estimates.Length > 0 ? estimates.Sum() : null,
            ByUseCase = counts, CreatedAtUtc = now, Budget = request.IsDryRun ? await budget.ReadAsync(cancellationToken) : null,
        });
    }

    /// <inheritdoc />
    public async Task<Result<PostRerunStatusModel>> GetRunAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        if (await PostgresReprocessingRepository.ReadRunAsync(dataSource, runId, cancellationToken) is not { } run)
            return Result<PostRerunStatusModel>.Fail(AppErrorFactory.NotFound("The re-run was not found."));

        var remaining = await PostgresReprocessingRepository.ProgressAsync(dataSource, runId, clock.UtcNow, cancellationToken);

        return Result<PostRerunStatusModel>.Ok(new PostRerunStatusModel
        {
            RunId = runId, Scope = run.Scope, UseCases = run.UseCases, SinceUtc = run.Since, PromptBefore = run.PromptBefore,
            RequestedBy = run.By, CreatedAtUtc = run.At,
            Requested = StoreJson.Read(run.Counts, new SortedDictionary<string, PostRerunCounts>(StringComparer.Ordinal)),
            Remaining = remaining, IsDone = remaining.Count == 0,
        });
    }

    /// <inheritdoc />
    public async Task<PostProcessingStatusModel> GetStatusAsync(CancellationToken cancellationToken = default) =>
        new() { Parked = await PostgresReprocessingRepository.ParkedAsync(dataSource, cancellationToken) };

    /// <inheritdoc />
    public async Task<Result<PostEvalSetModel>> BuildEvalSetAsync(PostEvalSetRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (services.GetService<IEvalsBroker>() is not { } evals)
            return Result<PostEvalSetModel>.Fail(AppErrorFactory.Conflict("The shared AI eval bench is not composed in this host."));
        if (string.IsNullOrWhiteSpace(request.Set) || !SetKey().IsMatch(request.Set))
            return Invalid<PostEvalSetModel>("A set key is lowercase letters, digits and hyphens.");
        if (!PostReprocessingConstants.UseCases.Contains(request.UseCase))
            return Invalid<PostEvalSetModel>($"The use case is one of {string.Join(", ", PostReprocessingConstants.UseCases)}.");
        if (request.Sample is < 1 or > PostReprocessingConstants.MaxSample)
            return Invalid<PostEvalSetModel>($"Sample 1 to {PostReprocessingConstants.MaxSample} posts.");
        if (request.ContentSourceIds.Count > PostReprocessingConstants.MaxContentSources)
            return Invalid<PostEvalSetModel>($"List at most {PostReprocessingConstants.MaxContentSources} sources.");
        if (request.Expected is not (PostReprocessingConstants.ExpectedEmpty or PostReprocessingConstants.ExpectedCurrent))
            return Invalid<PostEvalSetModel>("Expected answers start empty or current.");

        bool isCreated = false;
        switch (await evals.GetSetAsync(request.Set, cancellationToken))
        {
            case Result<EvalSetModel>.Success { Value: var existing } when existing.UseCase != request.UseCase:
                return Result<PostEvalSetModel>.Fail(AppErrorFactory.Conflict($"The set evaluates {existing.UseCase}, not {request.UseCase}."));
            case Result<EvalSetModel>.Success:
                break;
            case Result<EvalSetModel>.Failure { Error.Type: AppErrorType.NotFound }:
                if (await evals.PutSetAsync(new EvalSetModel
                    {
                        Key = request.Set, UseCase = request.UseCase, ScoreFields = request.ScoreFields,
                        Note = string.IsNullOrWhiteSpace(request.Note) ? "Sampled from stored SCFD posts." : request.Note.Trim(),
                    }, cancellationToken) is Result<EvalSetModel>.Failure { Error: var putError })
                    return Result<PostEvalSetModel>.Fail(putError);

                isCreated = true;
                break;
            case Result<EvalSetModel>.Failure { Error: var error }:
                return Result<PostEvalSetModel>.Fail(error);
        }

        bool current = request.Expected == PostReprocessingConstants.ExpectedCurrent;
        var sampled = await PostgresReprocessingRepository.SampleAsync(dataSource, request.UseCase, [.. request.ContentSourceIds.Distinct()],
            request.SinceUtc?.ToUniversalTime(), request.Sample, request.Seed, current, cancellationToken);
        var present = isCreated ? new HashSet<string>(StringComparer.Ordinal)
            : (await evals.ListItemsAsync(request.Set, cancellationToken)).Match(
                items => items.Select(item => item.Subject).OfType<string>().ToHashSet(StringComparer.Ordinal),
                _ => new HashSet<string>(StringComparer.Ordinal));
        var added = new List<Guid>();
        foreach (var post in sampled)
        {
            string subject = $"{PostTagsConstants.SubjectPrefix}{post.PostId:D}@{post.Revision}";

            if (!present.Add(subject))
                continue;

            var item = await evals.AddItemAsync(new EvalItemDraft
            {
                Set = request.Set, Subject = subject, Expected = current ? post.Current ?? "{}" : "{}",
                Tags = [PostReprocessingConstants.UnreviewedTag, current ? "expected:current" : "expected:empty"],
                LabelledBy = current ? PostReprocessingConstants.CurrentAnswerLabel : null,
            }, cancellationToken);
            if (item is Result<EvalItemModel>.Success { Value: var model })
                added.Add(model.Id);
        }

        return Result<PostEvalSetModel>.Ok(new PostEvalSetModel
        {
            Set = request.Set, UseCase = request.UseCase, IsCreated = isCreated, Sampled = sampled.Count, Added = added.Count,
            Skipped = sampled.Count - added.Count, ItemIds = added,
        });
    }

    private static AppError? Validate(PostRerunRequest request)
    {
        int scopes = (request.PostIds.Count > 0 ? 1 : 0) + (request.ContentSourceIds.Count > 0 ? 1 : 0) + (request.ShouldIncludeAllContentSources ? 1 : 0);

        if (scopes != 1)
            return AppErrorFactory.Validation("Name posts, list sources or pick all sources: exactly one scope.");
        if (request.PostIds.Count > PostReprocessingConstants.MaxPosts)
            return AppErrorFactory.Validation($"Name at most {PostReprocessingConstants.MaxPosts} posts.");
        if (request.ContentSourceIds.Count > PostReprocessingConstants.MaxContentSources)
            return AppErrorFactory.Validation($"List at most {PostReprocessingConstants.MaxContentSources} sources.");
        if (request.UseCases.Any(useCase => !PostReprocessingConstants.UseCases.Contains(useCase)))
            return AppErrorFactory.Validation($"The use cases are {string.Join(", ", PostReprocessingConstants.UseCases)}.");

        return request.PromptBefore is <= 0 ? AppErrorFactory.Validation("The prompt version is positive.") : null;
    }

    /// <summary>Prices a use case's queued posts from recent production inferences on its first route.</summary>
    private async Task<PostRerunCounts> EstimateAsync(string useCase, PostRerunCounts counts, DateTimeOffset now, CancellationToken ct)
    {
        string? model = (useCase == PostTagsConstants.UseCase ? tagOptions.Value.Models : extractionOptions.Value.Models).FirstOrDefault();
        counts = counts with { Model = model };

        if (model is null || services.GetService<IInferencesBroker>() is not { } inferences
            || await inferences.ListAsync(new InferenceQuery { UseCase = useCase, FromUtc = now - CostWindow, Limit = CostSample }, ct)
                is not Result<IReadOnlyList<InferenceModel>>.Success { Value: var rows })
            return counts;

        var perPost = rows.Where(row => row.EvalRunId is null && $"{row.Provider}/{row.Model}" == model)
            .GroupBy(row => row.Subject ?? row.Id.ToString("D"), StringComparer.Ordinal)
            .Select(post => post.Sum(row => row.CostMicroUsd))
            .ToArray();

        if (perPost.Length == 0)
            return counts;

        long cost = (long)Math.Round(perPost.Average());
        return counts with { CostPerPostMicroUsd = cost, CostBasis = perPost.Length, EstimatedCostMicroUsd = cost * counts.Queued };
    }

    private static Result<T> Invalid<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Validation(message));

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SetKey();
}
