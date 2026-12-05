using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents a current post and the evidence available to a search client.</summary>
public sealed record PostSearchHit(
    Guid PostId,
    int Revision,
    Guid PostSourceId,
    string ExternalUrl,
    IReadOnlyList<string> SupportingUrls,
    PostSearchHitKind Kind,
    string? Title,
    string Excerpt,
    string? Summary,
    DateTimeOffset? PublishedAtUtc,
    IReadOnlyList<PostDate> Dates,
    IReadOnlyList<string> Places,
    IReadOnlyList<string> Tags,
    int Rank,
    double Closeness)
{
    /// <summary>Gets the evidence-backed property facts for a real-estate hit.</summary>
    public ListingSearchFacts? Listing { get; init; }
}

/// <summary>Identifies a provider and model used at a search stage.</summary>
public sealed record PostSearchModel(string Stage, string Provider, string Model, int? PromptVersion = null);

/// <summary>Describes the scoring algorithm, candidate retrieval methods and models that ran.</summary>
public sealed record PostSearchMethod(PostSearchMode Mode, string Ranking, IReadOnlyList<PostSearchMode> CandidateModes,
    IReadOnlyList<PostSearchModel> Models, int RankingBatches = 0, PostSearchSort SortBy = PostSearchSort.Relevance);

/// <summary>Returns ranked evidence and the page indices of the saved search.</summary>
public sealed record PostSearchResult(
    IReadOnlyList<PostSearchHit> Hits,
    PostSearchMethod Method,
    Guid SearchId,
    int PageSize,
    int PageToken,
    int? NextPageToken,
    bool HasMore,
    DateTimeOffset ExpiresAtUtc,
    bool IsCandidateLimitReached,
    PostSearchAnswer? Answer = null);

/// <summary>Returns one statement with references into the answer's evidence array, starting at 1.</summary>
public sealed record PostSearchClaim(string Text, IReadOnlyList<int> Citations);

/// <summary>Returns the grounded claims and their evidence. An empty claims array signals insufficient evidence.</summary>
public sealed record PostSearchAnswer(IReadOnlyList<PostSearchClaim> Claims, IReadOnlyList<PostSearchHit> Evidence, PostSearchModel? Model);
