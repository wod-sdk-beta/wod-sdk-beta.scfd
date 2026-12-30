using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents a current post and the evidence available to a search client.</summary>
public sealed record PostSearchHit(
    Guid PostId,
    int Revision,
    Guid ContentSourceId,
    string ExternalUrl,
    IReadOnlyList<string> SupportingUrls,
    PostSearchHitType Type,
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

/// <summary>Represents the provider and model used at a search stage.</summary>
public sealed record PostSearchModel(
    string Stage,
    string Provider,
    string Model,
    int? PromptVersion = null);

/// <summary>Represents how a search retrieved and scored its results.</summary>
public sealed record PostSearchMethod(
    PostSearchModeType ModeType,
    string Ranking,
    IReadOnlyList<PostSearchModeType> CandidateModes,
    IReadOnlyList<PostSearchModel> Models,
    int RankingBatches = 0,
    PostSearchSortType SortType = PostSearchSortType.Relevance);

/// <summary>Represents ranked evidence and pagination for a saved search.</summary>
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

/// <summary>Represents a statement supported by references to search evidence.</summary>
/// <remarks>Citation indices start at one.</remarks>
public sealed record PostSearchClaim(string Text, IReadOnlyList<int> Citations);

/// <summary>Represents the grounded claims and evidence of a search answer.</summary>
/// <remarks>An empty claims collection signals insufficient evidence.</remarks>
public sealed record PostSearchAnswer(
    IReadOnlyList<PostSearchClaim> Claims,
    IReadOnlyList<PostSearchHit> Evidence,
    PostSearchModel? Model);
