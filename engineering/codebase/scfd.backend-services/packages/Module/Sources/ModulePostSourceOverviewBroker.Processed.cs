using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Ai.Inferences;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using static WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads a source's processed posts: the tags answer each post carries and the extraction answer about the same
/// content, with each answer's cost, latency and token counts from the AI module's inference log.</summary>
internal sealed partial class ModulePostSourceOverviewBroker
{
    /// <summary>The most inference rows read per post revision when matching an answer to its attempt.</summary>
    private const int InferencesPerSubject = 100;

    /// <inheritdoc />
    public async Task<Result<PostSourceProcessedPage>> QueryPostSourceProcessedAsync(Guid postSourceId, PostSourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourceProcessedPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source)) as IPostSourceConfigurationProvider;
        var started = PostSourceProcessedQuerySelection.Start(source, query, time.GetUtcNow(), pipelines, adapter);

        if (started is Result<PostSourceProcessedQuerySelection>.Failure { Error: var error })
            return Result<PostSourceProcessedPage>.Fail(error);

        var selection = ((Result<PostSourceProcessedQuerySelection>.Success)started).Value;
        var (page, shown) = await PostgresPostSourceOverviewReadRepository.ReadProcessedPageAsync(dataSource, source.Id, selection,
            query.Search?.Trim() ?? "", cancellationToken);
        var attempts = ById(await SubjectsAsync(shown, cancellationToken));
        return Result<PostSourceProcessedPage>.Ok(page with { Items = [.. shown.Select(row => Priced(row, attempts))] });
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceProcessedPostDetailsModel>> GetPostSourceProcessedPostAsync(Guid postSourceId, Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<PostSourceProcessedPostDetailsModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        List<ProcessedPostModel> rows;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
            rows = await PostgresPostSourceOverviewReadRepository.ReadProcessedPostsAsync(connection, null, source.Id, [postId], cancellationToken);

        if (rows.Count == 0)
            return Result<PostSourceProcessedPostDetailsModel>.Fail(PostSourceProcessedQueryRules.PostNotFound(postSourceId, postId));

        var row = rows[0];
        var logged = await SubjectsAsync([row], cancellationToken);
        var post = Priced(row, ById(logged));
        var passes = new List<ProcessedPassModel>
        {
            new()
            {
                PassType = ProcessingPassType.PostTags, Status = post.Tags.Status, ErrorType = post.Tags.ErrorType,
                InferenceId = row.TagsInference?.InferenceId, Answer = post.Tags.Answer,
                Attempts = post.Tags.Answer.Rule is null ? AttemptsOf(PostTagsConstants.UseCase, row.TagsInference, logged) : [],
            },
        };
        if (post.Extraction is { } extraction)
            passes.Add(new ProcessedPassModel
            {
                PassType = Stored<ProcessingPassType>(UseCaseText(extraction.UseCaseType)), Status = extraction.Status, ErrorType = extraction.ErrorType,
                InferenceId = row.ExtractionInference?.InferenceId, Answer = extraction.Answer,
                Attempts = AttemptsOf(UseCaseText(extraction.UseCaseType), row.ExtractionInference, logged),
            });

        return Result<PostSourceProcessedPostDetailsModel>.Ok(new PostSourceProcessedPostDetailsModel
        {
            Post = post, Evidence = EvidenceOf(post.Extraction?.UseCaseType, row.ExtractionAnswer), Passes = passes,
        });
    }

    /// <summary>Returns the row's post with each answer priced from the inference log.</summary>
    private static PostSourceProcessedPostModel Priced(ProcessedPostModel row, IReadOnlyDictionary<Guid, InferenceModel> attempts) =>
        row.Post with
        {
            Tags = row.Post.Tags with { Answer = Priced(row.Post.Tags.Answer, row.TagsInference, attempts) },
            Extraction = row.Post.Extraction is { } extraction
                ? extraction with { Answer = Priced(extraction.Answer, row.ExtractionInference, attempts) }
                : null,
        };

    /// <summary>Reads the inference log's rows for each post revision the answers name, one read per revision; empty when
    /// the host composes no inference log.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>>> SubjectsAsync(IReadOnlyList<ProcessedPostModel> rows,
        CancellationToken ct)
    {
        var found = new Dictionary<string, IReadOnlyList<InferenceModel>>(StringComparer.Ordinal);

        if (services.GetService<IInferencesBroker>() is not { } inferences)
            return found;

        var subjects = rows.SelectMany(row => new[] { row.TagsInference, row.ExtractionInference }).OfType<AttemptKeyModel>()
            .Select(key => key.Subject).Distinct(StringComparer.Ordinal);
        foreach (var subject in subjects)
            if (await inferences.ListAsync(new InferenceQuery { Subject = subject, Limit = InferencesPerSubject }, ct)
                is Result<IReadOnlyList<InferenceModel>>.Success { Value: var attempts })
                found[subject] = attempts;

        return found;
    }

    /// <summary>Indexes every logged attempt by its inference id, to price the answer each one produced.</summary>
    private static IReadOnlyDictionary<Guid, InferenceModel> ById(IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>> subjects) =>
        subjects.Values.SelectMany(attempts => attempts).GroupBy(attempt => attempt.Id).ToDictionary(group => group.Key, group => group.First());

    /// <summary>Returns a pass's attempts over the revision its answer is about, oldest first, leaving out eval calls.</summary>
    private static IReadOnlyList<ProcessedAttemptModel> AttemptsOf(string useCase, AttemptKeyModel? key,
        IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>> subjects) =>
        key is not null && subjects.TryGetValue(key.Subject, out var attempts)
            ? [.. attempts.Where(attempt => attempt.EvalRunId is null && string.Equals(attempt.UseCase, useCase, StringComparison.Ordinal))
                .OrderBy(attempt => attempt.AtUtc).ThenBy(attempt => attempt.Attempt)
                .Select(attempt => new ProcessedAttemptModel
                {
                    Id = attempt.Id, AtUtc = attempt.AtUtc, Provider = attempt.Provider, Model = attempt.Model,
                    PromptVersion = attempt.PromptVersion, Attempt = attempt.Attempt,
                    Outcome = attempt.Outcome, ErrorKind = attempt.ErrorKind,
                    Error = attempt.Error, CostMicroUsd = attempt.CostMicroUsd, IsPriced = attempt.Priced,
                    LatencyMs = attempt.LatencyMs, InputTokens = attempt.InputTokens, OutputTokens = attempt.OutputTokens,
                })]
            : [];

    private static ProcessedAnswerModel Priced(ProcessedAnswerModel answer, AttemptKeyModel? key, IReadOnlyDictionary<Guid, InferenceModel> attempts) =>
        key is not null && attempts.TryGetValue(key.InferenceId, out var attempt)
            ? answer with
            {
                CostMicroUsd = attempt.CostMicroUsd, LatencyMs = attempt.LatencyMs,
                InputTokens = attempt.InputTokens, OutputTokens = attempt.OutputTokens,
            }
            : answer;
}
