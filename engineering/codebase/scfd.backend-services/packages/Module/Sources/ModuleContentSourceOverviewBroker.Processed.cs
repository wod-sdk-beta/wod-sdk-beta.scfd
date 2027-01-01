using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using static WoD.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads a source's processed posts: tags and extraction answers, priced from the inference log.</summary>
internal sealed partial class ModuleContentSourceOverviewBroker
{
    /// <summary>The most inference rows read per post revision when matching an answer to its attempt.</summary>
    private const int InferencesPerSubject = 100;

    /// <inheritdoc />
    public async Task<Result<ContentSourceProcessedPage>> QueryContentSourceProcessedAsync(
        Guid contentSourceId,
        ContentSourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source }
            || await registry.GetAllPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<ContentSourceProcessedPage>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        if (processedValidator.Check(query) is { } invalid)
            return Result<ContentSourceProcessedPage>.Fail(invalid);

        var adapter = readers.Of(source) as IContentSourceConfigurationProvider;
        var started = ContentSourceProcessedQuerySelection.Start(source, query, clock.UtcNow, pipelines, adapter);

        if (started is Result<ContentSourceProcessedQuerySelection>.Failure { Error: var error })
            return Result<ContentSourceProcessedPage>.Fail(error.AtField(nameof(ContentSourceProcessedQuery.Cursor)));

        var selection = ((Result<ContentSourceProcessedQuerySelection>.Success)started).Value;
        var (selected, shown) = await PostgresContentSourceOverviewReadRepository.ReadProcessedPageAsync(dataSource, source.Id, selection.Core,
            query.Search?.Trim() ?? "", cancellationToken);
        var attempts = ById(await SubjectsAsync(shown, cancellationToken));

        return Result<ContentSourceProcessedPage>.Ok(selection.PageOf(selected, shown.ToDictionary(row => row.Post.PostId, row => Priced(row, attempts))));
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceProcessedPostDetailsModel>> GetContentSourceProcessedPostAsync(
        Guid contentSourceId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<ContentSourceProcessedPostDetailsModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        List<ProcessedPostModel> rows;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
            rows = await PostgresContentSourceOverviewReadRepository.ReadProcessedPostsAsync(connection, null, source.Id, [postId], cancellationToken);

        if (rows.Count == 0)
            return Result<ContentSourceProcessedPostDetailsModel>.Fail(ContentSourceProcessedQueryRules.PostNotFound(contentSourceId, postId));

        var row = rows[0];
        var logged = await SubjectsAsync([row], cancellationToken);
        var post = Priced(row, ById(logged));
        var passes = new List<ProcessedPassModel>
        {
            new()
            {
                PassType = ProcessingPassType.PostTags, Status = post.Tags.Status, ErrorType = post.Tags.ErrorType,
                IsParked = post.Tags.IsParked, FailureCount = post.Tags.FailureCount,
                InferenceId = row.TagsInference?.InferenceId, Answer = post.Tags.Answer,
                Attempts = post.Tags.Answer.Rule is null ? AttemptsOf(PostTagsConstants.UseCase, row.TagsInference, logged) : [],
            },
        };
        if (post.Extraction is { } extraction)
            passes.Add(new ProcessedPassModel
            {
                PassType = Stored<ProcessingPassType>(UseCaseText(extraction.UseCaseType)), Status = extraction.Status, ErrorType = extraction.ErrorType,
                IsParked = extraction.IsParked, FailureCount = extraction.FailureCount,
                InferenceId = row.ExtractionInference?.InferenceId, Answer = extraction.Answer,
                Attempts = AttemptsOf(UseCaseText(extraction.UseCaseType), row.ExtractionInference, logged),
            });

        return Result<ContentSourceProcessedPostDetailsModel>.Ok(new ContentSourceProcessedPostDetailsModel
        {
            Post = post, Evidence = EvidenceOf(post.Extraction?.UseCaseType, row.ExtractionAnswer), Passes = passes,
        });
    }

    /// <summary>Returns the row's post with each answer priced from the inference log.</summary>
    private static ContentSourceProcessedPostModel Priced(ProcessedPostModel row, IReadOnlyDictionary<Guid, InferenceModel> attempts)
    {
        return row.Post with
        {
            Tags = row.Post.Tags with { Answer = Priced(row.Post.Tags.Answer, row.TagsInference, attempts) },
            Extraction = row.Post.Extraction is { } extraction
                ? extraction with { Answer = Priced(extraction.Answer, row.ExtractionInference, attempts) }
                : null,
        };
    }

    /// <summary>Reads the inference log's rows per post revision the answers name; empty without a log.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>>> SubjectsAsync(
        IReadOnlyList<ProcessedPostModel> rows,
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
    private static IReadOnlyDictionary<Guid, InferenceModel> ById(IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>> subjects)
    {
        return subjects.Values.SelectMany(attempts => attempts).GroupBy(attempt => attempt.Id).ToDictionary(group => group.Key, group => group.First());
    }

    /// <summary>Returns a pass's attempts over its answer's revision, oldest first, without eval calls.</summary>
    private static IReadOnlyList<ProcessedAttemptModel> AttemptsOf(
        string useCase,
        AttemptKeyModel? key,
        IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>> subjects)
    {
        return key is not null && subjects.TryGetValue(key.Subject, out var attempts)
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
    }

    private static ProcessedAnswerModel Priced(
        ProcessedAnswerModel answer,
        AttemptKeyModel? key,
        IReadOnlyDictionary<Guid, InferenceModel> attempts)
    {
        return key is not null && attempts.TryGetValue(key.InferenceId, out var attempt)
            ? answer with
            {
                CostMicroUsd = attempt.CostMicroUsd, LatencyMs = attempt.LatencyMs,
                InputTokens = attempt.InputTokens, OutputTokens = attempt.OutputTokens,
            }
            : answer;
    }
}
