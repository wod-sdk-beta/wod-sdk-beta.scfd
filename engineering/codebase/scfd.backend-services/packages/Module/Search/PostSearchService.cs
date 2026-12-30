using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Paging.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed class PostSearchService(
    PostgresPostSearchRepository repository,
    PostSearchAi ai,
    IUtcClock clock,
    IValidator<PostSearchStartQuery> startValidator,
    IValidator<PostSearchSavedPage> savedPageValidator)
    : IPostSearchService
{
    private static readonly TimeSpan SnapshotLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan RankingReuseWindow = TimeSpan.FromMinutes(1);

    /// <summary>Holds how many ranked posts a text search saves: ten pages of the largest page size.</summary>
    private const int MaxSavedMatches = 10 * PaginationConstants.MaxPageSize;

    /// <inheritdoc />
    public async Task<Result<PostSearchResult>> StartSearchAsync(
        PostSearchStartQuery query,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        if (startValidator.Check(query) is { } invalid)
            return Result<PostSearchResult>.Fail(invalid);

        var criteria = new PostSearchCriteria
        {
            SearchText = query.SearchText.Trim().Normalize(),
            ModeType = query.ModeType,
            IncludeContentSourceIds = query.ContentSourceFilter.IncludeContentSourceIds.Distinct().Order().ToArray(),
            ExcludeContentSourceIds = query.ContentSourceFilter.ExcludeContentSourceIds.Distinct().Order().ToArray(),
            IncludeContentPublisherIds = query.ContentSourceFilter.IncludeContentPublisherIds.Distinct().Order().ToArray(),
            ExcludeContentPublisherIds = query.ContentSourceFilter.ExcludeContentPublisherIds.Distinct().Order().ToArray(),
            Kind = (query.RealEstate is null ? query.Type : PostSearchType.Listing)?.ToString().ToLowerInvariant(),
            Tag = string.IsNullOrWhiteSpace(query.Tag) ? null : query.Tag.Trim().ToLowerInvariant(),
            DateFilter = query.DateFilter,
            RealEstate = query.RealEstate,
        };

        AiRankingConfiguration? aiConfiguration = null;
        if (query.ModeType == PostSearchModeType.Ai)
        {
            var configuration = await ai.ReadRankingConfigurationAsync(cancellationToken);

            if (configuration is Result<AiRankingConfiguration>.Failure { Error: var configurationError })
                return Result<PostSearchResult>.Fail(configurationError);

            aiConfiguration = ((Result<AiRankingConfiguration>.Success)configuration).Value;
        }

        int pageSize = query.Pagination.PageSize;
        byte[]? requestHash = aiConfiguration is { Prompts.Count: 0 }
            ? null : PostSearchRequestHash.Create(criteria, tenantId, pageSize, aiConfiguration);
        PostSearchResult? page = null;

        if (requestHash is not null && await repository.FindReusableSnapshotAsync(
                requestHash, tenantId, clock.UtcNow, cancellationToken) is { } saved)
        {
            var cachedPage = await PageAsync(saved, query.Pagination, cancellationToken);

            if (cachedPage.Hits.Count == Math.Min(pageSize, saved.LastPosition))
                page = cachedPage;
        }

        if (page is null)
        {
            var ranking = await RankAsync(criteria, query.ModeType, pageSize, cancellationToken);

            if (ranking is Result<SearchRanking>.Failure { Error: var failure })
                return Result<PostSearchResult>.Fail(failure);

            var ranked = ((Result<SearchRanking>.Success)ranking).Value;
            var now = clock.UtcNow;
            var snapshot = new SearchSnapshot(Guid.CreateVersion7(now), criteria,
                ranked.Method with { SortType = PostSearchDates.SortBy(criteria) }, now + SnapshotLifetime, pageSize,
                ranked.IsLimited, ranked.Matches.Count);
            // An active prompt can change while the model is ranking. Retain the snapshot for paging even if it cannot be reused.
            bool promptMatches = aiConfiguration is null || ranked.Prompt is { } prompt && aiConfiguration.Prompts.Contains(prompt);
            var reusableHash = ranked.Matches.Count > 0 && promptMatches ? requestHash : null;
            DateTimeOffset? reusableUntil = reusableHash is not null ? now + RankingReuseWindow : null;
            await repository.SaveSnapshotAsync(snapshot, tenantId, ranked.Matches, reusableHash, reusableUntil, now, cancellationToken);

            page = await PageAsync(snapshot, query.Pagination, cancellationToken);
        }

        if (!query.ShouldIncludeAnswer)
            return Result<PostSearchResult>.Ok(page);

        var answer = await ai.AnswerAsync(criteria, page.Hits, cancellationToken);

        return answer is null
            ? Result<PostSearchResult>.Fail(PostSearchErrorTexts.AnswerInvalid.ToError(AppErrorType.ExternalUnavailable))
            : Result<PostSearchResult>.Ok(page with { Answer = answer });
    }

    /// <inheritdoc />
    public async Task<Result<PostSearchResult>> ReadSavedPageAsync(
        PostSearchReadSavedPageQuery query,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        if (savedPageValidator.Check(query.Page) is { } invalid)
            return Result<PostSearchResult>.Fail(invalid);

        var saved = await repository.ReadSnapshotAsync(query.Page.SearchId, tenantId, clock.UtcNow, cancellationToken);

        if (saved is null || saved.Criteria.RealEstate?.Type != query.ListingType)
            return Result<PostSearchResult>.Fail(
                PostSearchErrorTexts.SavedSearchUnavailable.ToFieldError(nameof(PostSearchSavedPage.SearchId)));

        var pagination = IndexedPaginationModel.Resolve(query.Page, saved.PageSize);
        var page = await PageAsync(saved, pagination, cancellationToken);

        return Result<PostSearchResult>.Ok(page);
    }

    private async Task<Result<SearchRanking>> RankAsync(
        PostSearchCriteria query,
        PostSearchModeType mode,
        int pageSize,
        CancellationToken ct)
    {
        bool allowManual = PostgresPostSearchRepository.IsManualAllowed(query);

        if (mode == PostSearchModeType.Text)
        {
            // The one match asked past the cap tells that more posts matched.
            var matches = await repository.SearchKeywordsAsync(query, modelOnly: false, allowManual, MaxSavedMatches + 1, ct);

            var algorithm = query.SearchText.Length == 0 ? "listingBrowse" : "weightedFullText";

            return Result<SearchRanking>.Ok(new(matches.Take(MaxSavedMatches).ToArray(),
                new(PostSearchModeType.Text, algorithm, [PostSearchModeType.Text], []), matches.Count > MaxSavedMatches));
        }

        int candidateLimit = Math.Max(64, 2 * pageSize);
        // The keyword ranking selects the candidates. The model supplies the final scores.
        var found = await repository.SearchKeywordsAsync(query, modelOnly: true, allowManual, candidateLimit + 1, ct);
        bool isLimited = found.Count > candidateLimit;
        var selected = found.Take(candidateLimit).ToArray();

        var evidence = await repository.ReadCandidatesAsync(query, selected, ct);
        var scored = await ai.RankAsync(query, selected, evidence, ct);

        if (scored is null)
            return Result<SearchRanking>.Fail(PostSearchErrorTexts.ScoresInvalid.ToError(AppErrorType.ExternalUnavailable));

        var sort = PostSearchDates.SortBy(query);
        PostSearchModel[] models = scored.Prompt?.Model is { } model ? [model] : [];
        return Result<SearchRanking>.Ok(new(PostSearchDates.Order(scored.Matches, sort).ToArray(), new(PostSearchModeType.Ai, "aiRelevance",
            [PostSearchModeType.Text], models, scored.Batches), isLimited, scored.Prompt));
    }

    private async Task<PostSearchResult> PageAsync(
        SearchSnapshot snapshot,
        IndexedPaginationModel pagination,
        CancellationToken ct)
    {
        long after = (long)pagination.PageIndex * pagination.PageSize;
        long through = after + pagination.PageSize;

        // Each page owns a fixed range of saved ranks, even when some posts no longer qualify.
        PostSearchHit[] hits = after >= snapshot.LastPosition
            ? []
            : (await repository.ReadPageAsync(snapshot, (int)after, (int)Math.Min(through, snapshot.LastPosition), ct))
                .Select(item => item.Hit).OfType<PostSearchHit>().ToArray();
        bool more = through < snapshot.LastPosition;

        return new(hits, snapshot.Method, snapshot.Id, pagination.PageSize, pagination.PageIndex,
            more ? pagination.PageIndex + 1 : null, more, snapshot.ExpiresAt, snapshot.IsCandidateLimitReached);
    }

    private sealed record SearchRanking(
        IReadOnlyList<SearchMatch> Matches,
        PostSearchMethod Method,
        bool IsLimited = false,
        AiRankingPrompt? Prompt = null);
}
