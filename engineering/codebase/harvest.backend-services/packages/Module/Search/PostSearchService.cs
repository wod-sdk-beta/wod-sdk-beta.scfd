using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Paging.Models;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Pagination.Constants;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal sealed partial class PostSearchService(PostSearchStore store, PostSearchAi ai, IServiceProvider services,
    TimeProvider time, ILogger<PostSearchService> logger, IRegistrationBroker registry) : IPostSearchService
{
    private static readonly string InvalidPagination = FormattableString.Invariant(
        $"Search requires a container, a nonnegative page token and a page size from {PaginationConstants.MinPageSize} to {PaginationConstants.MaxPageSize}.");
    private static readonly TimeSpan SnapshotLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan RankingReuseWindow = TimeSpan.FromMinutes(1);

    /// <inheritdoc />
    public async Task<Result<PostSearchResult>> StartSearchAsync(
        PostSearchStartQuery query, Guid? tenantId, bool embeddingsEnabled, CancellationToken cancellationToken)
    {
        if (Validate(query) is { } error)
            return Result<PostSearchResult>.Fail(error);

        bool sharedOnly = tenantId.HasValue;

        var criteria = new PostSearchCriteria
        {
            ContainerId = query.ContainerId,
            SearchText = query.SearchText.Trim().Normalize(),
            Mode = query.Mode,
            IncludeSourceIds = query.SourceFilter.IncludeSourceIds.Distinct().Order().ToArray(),
            ExcludeSourceIds = query.SourceFilter.ExcludeSourceIds.Distinct().Order().ToArray(),
            IncludeSourceGroupIds = query.SourceFilter.IncludeSourceGroupIds.Distinct().Order().ToArray(),
            ExcludeSourceGroupIds = query.SourceFilter.ExcludeSourceGroupIds.Distinct().Order().ToArray(),
            Kind = (query.RealEstate is null ? query.Kind : PostSearchKind.Listing)?.ToString().ToLowerInvariant(),
            Tag = string.IsNullOrWhiteSpace(query.Tag) ? null : query.Tag.Trim().ToLowerInvariant(),
            DateFilter = query.DateFilter,
            RealEstate = query.RealEstate,
        };

        var embeddings = query.Mode == PostSearchMode.Text ? null : services.GetService<IPostSearchEmbeddings>();
        if (query.Mode == PostSearchMode.Vector && embeddings is null)
            return Result<PostSearchResult>.Fail(AppErrorFactory.ExternalUnavailable("The embedding provider is not configured."));

        AiRankingConfiguration? aiConfiguration = null;
        if (query.Mode == PostSearchMode.Ai)
        {
            var configuration = await ai.ReadRankingConfigurationAsync(cancellationToken);

            if (configuration is Result<AiRankingConfiguration>.Failure { Error: var configurationError })
                return Result<PostSearchResult>.Fail(configurationError);

            aiConfiguration = ((Result<AiRankingConfiguration>.Success)configuration).Value;
        }

        int pageSize = query.Pagination.PageSize;
        var embeddingIdentity = embeddingsEnabled && embeddings is not null ? CacheModel(embeddings) : null;
        byte[]? requestHash = aiConfiguration is { Prompts.Count: 0 }
            ? null : PostSearchRequestHash.Create(criteria, tenantId, pageSize, embeddingIdentity, aiConfiguration);
        PostSearchResult? page = null;

        if (requestHash is not null && await store.FindReusableSnapshotAsync(
                requestHash, query.ContainerId, tenantId, time.GetUtcNow(), cancellationToken) is { } saved)
        {
            var cachedPage = await PageAsync(saved, sharedOnly, query.Pagination, cancellationToken);

            if (cachedPage.Hits.Count == Math.Min(pageSize, saved.LastPosition))
                page = cachedPage;
        }

        if (page is null)
        {
            var ranking = await RankAsync(criteria, query.Mode, sharedOnly, pageSize, embeddings, cancellationToken);

            if (ranking is Result<SearchRanking>.Failure { Error: var failure })
                return Result<PostSearchResult>.Fail(failure);

            var ranked = ((Result<SearchRanking>.Success)ranking).Value;
            var now = time.GetUtcNow();
            var snapshot = new SearchSnapshot(Guid.NewGuid(), criteria,
                ranked.Method with { SortBy = PostSearchDates.SortBy(criteria) }, now + SnapshotLifetime, pageSize,
                ranked.Limited, ranked.Matches.Count);
            // An active prompt can change while the model is ranking. Retain the snapshot for paging even if it cannot be reused.
            bool promptMatches = aiConfiguration is null || ranked.Prompt is { } prompt && aiConfiguration.Prompts.Contains(prompt);
            var reusableHash = ranked.Matches.Count > 0 && promptMatches ? requestHash : null;
            DateTimeOffset? reusableUntil = reusableHash is not null ? now + RankingReuseWindow : null;
            await store.SaveSnapshotAsync(snapshot, tenantId, ranked.Matches, reusableHash, reusableUntil, now, cancellationToken);

            page = await PageAsync(snapshot, sharedOnly, query.Pagination, cancellationToken);
        }

        if (!query.IncludeAnswer)
            return Result<PostSearchResult>.Ok(page);

        var answer = await ai.AnswerAsync(criteria, page.Hits, cancellationToken);

        return answer is null
            ? Result<PostSearchResult>.Fail(AppErrorFactory.ExternalUnavailable("The model returned no valid grounded answer."))
            : Result<PostSearchResult>.Ok(page with { Answer = answer });
    }

    /// <inheritdoc />
    public async Task<Result<PostSearchResult>> ReadSavedPageAsync(
        PostSearchReadSavedPageQuery query, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (!IsValidPage(query.ContainerId, query.PageSize, query.PageToken))
            return Result<PostSearchResult>.Fail(AppErrorFactory.Validation(InvalidPagination));

        if (query.SearchId == Guid.Empty || query.HasInitialSearchInputs)
            return Result<PostSearchResult>.Fail(AppErrorFactory.Validation(
                "Read a saved search with its container, search ID, page token and optional page size."));

        var saved = await store.ReadSnapshotAsync(query.SearchId, query.ContainerId, tenantId, time.GetUtcNow(), cancellationToken);

        if (saved is null || saved.Criteria.RealEstate?.Type != query.ListingType)
            return Result<PostSearchResult>.Fail(AppErrorFactory.Validation("The search ID is invalid or expired for this scope."));

        var pagination = IndexedPaginationModel.Resolve(query, saved.PageSize);
        var page = await PageAsync(saved, tenantId.HasValue, pagination, cancellationToken);

        return Result<PostSearchResult>.Ok(page);
    }

    /// <inheritdoc />
    public async Task<Result<PostSearchIndexed>> IndexAsync(Guid containerId, int limit, bool listingsOnly, CancellationToken cancellationToken)
    {
        if (containerId == Guid.Empty || limit is < 1 or > 64)
            return Result<PostSearchIndexed>.Fail(AppErrorFactory.Validation("An index batch requires a container and a limit from 1 to 64."));
        if (services.GetService<IPostSearchEmbeddings>() is not { } provider)
            return Result<PostSearchIndexed>.Fail(AppErrorFactory.ExternalUnavailable("The embedding provider is not configured."));

        var model = CacheModel(provider);
        var pending = await store.PendingEmbeddingsAsync(containerId, model, limit, listingsOnly, cancellationToken);

        if (pending.Count == 0)
            return Result<PostSearchIndexed>.Ok(new(0, 0));

        var vectors = await GenerateAsync(provider, pending.Select(item => item.Text).ToArray(), cancellationToken);

        if (vectors is null)
            return Result<PostSearchIndexed>.Fail(AppErrorFactory.ExternalUnavailable("The embedding provider did not return a valid batch."));

        int indexed = 0;
        for (int i = 0; i < pending.Count; i++)
            indexed += await store.SaveEmbeddingAsync(containerId, model, pending[i], vectors[i], listingsOnly, cancellationToken);

        return Result<PostSearchIndexed>.Ok(new(pending.Count, indexed));
    }

    private async Task<Result<SearchRanking>> RankAsync(PostSearchCriteria query, PostSearchMode mode, bool sharedOnly, int pageSize,
        IPostSearchEmbeddings? embeddings, CancellationToken ct)
    {
        bool allowManual = PostSearchStore.AllowsManual(query, sharedOnly);

        if (mode == PostSearchMode.Text)
        {
            var matches = await store.SearchKeywordsAsync(query, sharedOnly, modelOnly: false, allowManual, limit: null, ct);

            var algorithm = query.SearchText.Length == 0 ? "listingBrowse" : "weightedFullText";

            return Result<SearchRanking>.Ok(new(matches, new(PostSearchMode.Text, algorithm, [PostSearchMode.Text], [])));
        }

        if (mode == PostSearchMode.Vector)
            return (await ReadVectorsAsync(query, sharedOnly, allowManual, limit: null, embeddings, ct)).Match(
                vector => Result<SearchRanking>.Ok(new(vector.Matches, new(PostSearchMode.Vector, "cosineSimilarity",
                    [PostSearchMode.Vector], vector.Model is null ? [] : [vector.Model]))),
                Result<SearchRanking>.Fail);

        int candidateLimit = Math.Max(64, 2 * pageSize);
        var textTask = store.SearchKeywordsAsync(query, sharedOnly, modelOnly: true, allowManual, candidateLimit + 1, ct);
        var vectorTask = ReadVectorsAsync(query, sharedOnly, allowManual, candidateLimit + 1, embeddings, ct);
        await Task.WhenAll(textTask, vectorTask);
        var text = await textTask;
        var semantic = await vectorTask is Result<VectorRanking>.Success { Value: var vectors } ? vectors : new([], null);

        // Reciprocal ranks select candidates across the two retrieval methods. The model supplies the final scores.
        var fused = ReciprocalRank(text).Concat(ReciprocalRank(semantic.Matches))
            .GroupBy(item => item.Match.PostId)
            .OrderByDescending(group => group.Sum(item => item.Score))
            .ThenBy(group => group.Key)
            .Select(group => group.First().Match);
        var sort = PostSearchDates.SortBy(query);
        var candidates = PostSearchDates.Order(fused, sort)
            .DistinctBy(match => match.DuplicateGroup)
            .Take(candidateLimit + 1)
            .ToArray();
        bool limited = candidates.Length > candidateLimit || text.Count > candidateLimit || semantic.Matches.Count > candidateLimit;
        var selected = candidates.Take(candidateLimit).ToArray();

        var evidence = await store.ReadCandidatesAsync(query, sharedOnly, selected, ct);
        var scored = await ai.RankAsync(query, selected, evidence, ct);

        if (scored is null)
            return Result<SearchRanking>.Fail(AppErrorFactory.ExternalUnavailable("The model did not return valid scores for every search batch."));

        var models = new[] { semantic.Model, scored.Prompt?.Model }.OfType<PostSearchModel>().ToArray();
        return Result<SearchRanking>.Ok(new(PostSearchDates.Order(scored.Matches, sort).ToArray(), new(PostSearchMode.Ai, "aiRelevance",
            semantic.Model is null ? [PostSearchMode.Text] : [PostSearchMode.Text, PostSearchMode.Vector], models, scored.Batches),
            limited, scored.Prompt));
    }

    private async Task<Result<VectorRanking>> ReadVectorsAsync(PostSearchCriteria query, bool sharedOnly, bool allowManual, int? limit,
        IPostSearchEmbeddings? provider, CancellationToken ct)
    {
        if (provider is null)
            return Result<VectorRanking>.Fail(AppErrorFactory.ExternalUnavailable("The embedding provider is not configured."));

        var model = CacheModel(provider);

        if (!await store.HasEmbeddingsAsync(query, sharedOnly, allowManual, model, ct))
            return Result<VectorRanking>.Ok(new([], null));
        if (await GenerateAsync(provider, [query.SearchText], ct) is not [var vector])
            return Result<VectorRanking>.Fail(AppErrorFactory.ExternalUnavailable("The embedding provider could not encode the query."));

        var matches = await store.SearchVectorsAsync(query, sharedOnly, allowManual, limit, model, vector, ct);

        return Result<VectorRanking>.Ok(new(matches, new("embedding", provider.Provider, provider.Model)));
    }

    private async Task<PostSearchResult> PageAsync(SearchSnapshot snapshot, bool sharedOnly, IndexedPaginationModel pagination,
        CancellationToken ct)
    {
        long after = (long)pagination.PageIndex * pagination.PageSize;
        long through = after + pagination.PageSize;

        // Each page owns a fixed range of saved ranks, even when some posts no longer qualify.
        PostSearchHit[] hits = after >= snapshot.LastPosition
            ? []
            : (await store.ReadPageAsync(snapshot, sharedOnly, (int)after, (int)Math.Min(through, snapshot.LastPosition), ct))
                .Select(item => item.Hit).OfType<PostSearchHit>().ToArray();
        bool more = through < snapshot.LastPosition;

        return new(hits, snapshot.Method, snapshot.Id, pagination.PageSize, pagination.PageIndex,
            more ? pagination.PageIndex + 1 : null, more, snapshot.ExpiresAt, snapshot.CandidateLimitReached);
    }

    private async Task<float[][]?> GenerateAsync(IPostSearchEmbeddings provider, IReadOnlyList<string> inputs, CancellationToken ct)
    {
        try
        {
            var generated = await provider.GenerateAsync(inputs.Select(input => PhoneScrub.Apply(input) ?? "").ToArray(), ct);

            if (generated.Count != inputs.Count)
                return null;

            var vectors = generated.Select(embedding => NormalizeVector(embedding.Span)).OfType<float[]>().ToArray();
            return vectors.Length == inputs.Count && vectors.All(vector => vector.Length == vectors[0].Length) ? vectors : null;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Post search embedding request failed with {ErrorType}.", exception.GetType().Name);
            return null;
        }
    }

    private static float[]? NormalizeVector(ReadOnlySpan<float> values)
    {
        if (values.Length is < 1 or > 4096)
            return null;

        double norm = 0;
        foreach (float value in values)
            norm += (double)value * value;

        if (norm <= 0 || !double.IsFinite(norm))
            return null;

        double scale = 1 / Math.Sqrt(norm);
        var vector = new float[values.Length];
        for (int i = 0; i < values.Length; i++)
            vector[i] = (float)(values[i] * scale);

        return vector;
    }

    private static IEnumerable<(SearchMatch Match, double Score)> ReciprocalRank(IReadOnlyList<SearchMatch> candidates) =>
        candidates.Select((match, index) => (match, 1d / (60 + index + 1)));

    private static string CacheModel(IPostSearchEmbeddings provider) => $"post-search:v1:{provider.CacheIdentity}";

    private static bool IsValidPage(Guid containerId, int? pageSize, int pageIndex) =>
        containerId != Guid.Empty && pageIndex >= PaginationConstants.FirstPageIndex
        && pageSize is not (< PaginationConstants.MinPageSize or > PaginationConstants.MaxPageSize);

    private static AppError? Validate(PostSearchStartQuery query)
    {
        if (!IsValidPage(query.ContainerId, query.Pagination.PageSize, query.Pagination.PageIndex))
            return AppErrorFactory.Validation(InvalidPagination);

        if (query.SourceFilter is not { } sourceFilter)
            return AppErrorFactory.Validation("Source and group filters must contain valid IDs.");

        var lists = new[] { sourceFilter.IncludeSourceIds, sourceFilter.ExcludeSourceIds,
            sourceFilter.IncludeSourceGroupIds, sourceFilter.ExcludeSourceGroupIds };

        if (lists.Any(list => list is null || list.Contains(Guid.Empty)))
            return AppErrorFactory.Validation("Source and group filters must contain valid IDs.");

        if (query.Pagination.PageIndex != PaginationConstants.FirstPageIndex)
            return AppErrorFactory.Validation(FormattableString.Invariant(
                $"A new search starts at page token {PaginationConstants.FirstPageIndex}. Later pages require a search ID."));

        bool requiresText = query.RealEstate is null || query.Mode != PostSearchMode.Text;
        if ((requiresText && string.IsNullOrWhiteSpace(query.SearchText)) || query.SearchText.Length > 400 || query.SearchText.Contains('\0')
            || !Enum.IsDefined(query.Mode) || query.IncludeAnswer && query.Mode != PostSearchMode.Ai)
            return AppErrorFactory.Validation("Use a valid mode and searchText up to 400 characters. Text is required for vector and AI search. Answers require AI mode.");

        if (query.RealEstate is { } listing && (!Enum.IsDefined(listing.Type)
            || listing.Transaction is { } transaction && !Enum.IsDefined(transaction)
            || listing.PropertyUse is { } use && !Enum.IsDefined(use)
            || query.DateFilter?.Type == PostSearchDateType.EventDate))
            return AppErrorFactory.Validation("Use valid real-estate filters and a post or harvest date range.");

        if (sourceFilter.IncludeSourceIds.Intersect(sourceFilter.ExcludeSourceIds).Any()
            || sourceFilter.IncludeSourceGroupIds.Intersect(sourceFilter.ExcludeSourceGroupIds).Any())
            return AppErrorFactory.Validation("A source or source group cannot be both included and excluded.");

        if (query.Kind is { } kind && !Enum.IsDefined(kind))
            return AppErrorFactory.Validation("The post kind is invalid.");

        if (query.Tag?.Length > 200 || query.Tag?.Contains('\0') == true)
            return AppErrorFactory.Validation("The search filters are invalid.");

        return PostSearchDates.Validate(query.DateFilter);
    }

    private sealed record SearchRanking(IReadOnlyList<SearchMatch> Matches, PostSearchMethod Method, bool Limited = false, AiRankingPrompt? Prompt = null);
    private sealed record VectorRanking(IReadOnlyList<SearchMatch> Matches, PostSearchModel? Model);
}
