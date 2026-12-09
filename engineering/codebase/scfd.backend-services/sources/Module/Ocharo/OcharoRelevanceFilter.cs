using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Selects what <see cref="OcharoFashionFilter"/> selects, plus the posts the AI tags place in Ocharo's pair: an
/// event under <c>style-fashion</c>, tagged by the model at <see cref="MinConfidence"/> or above.</summary>
/// <remarks>
///   - it reads the post's own tags: tier <see cref="ExtractionTierLevel.SmallModel"/> <c>type:event</c> and
///     <c>domain:style-fashion</c>, each scored at <see cref="MinConfidence"/> or above; the tags overlay writes every
///     ancestor of a node, so a post tagged <c>style-fashion/womens-fashion</c> carries <c>domain:style-fashion</c> too
///   - the model's confidence is the score every tag of its answer carries; a rule's tags (tier
///     <see cref="ExtractionTierLevel.Rules"/>) carry none and never count
///   - another product's pair, such as Haven's <c>listing</c> + <c>real-estate</c>, stays out of Ocharo's feed
///   - with tagging off no post carries a model tag, so the filter selects exactly what the rules select
///   - the key stays <see cref="FilterKey"/>, which stored subscriptions reference
/// </remarks>
public sealed class OcharoRelevanceFilter : IDeliveryPostFilter
{
    /// <summary>The stable subscription filter key.</summary>
    public const string FilterKey = "ocharo-relevance-v1";

    /// <summary>Holds the minimum accepted confidence score for a model tag.</summary>
    public const double MinConfidence = 0.5;

    /// <summary>Gets Ocharo's pair: an event under <c>style-fashion</c>.</summary>
    public static PostExtractionWant Wanted { get; } = new() { SubjectType = "event", Domain = "style-fashion" };

    private readonly OcharoFashionFilter rules = new();

    /// <inheritdoc />
    public string Key => FilterKey;

    /// <inheritdoc />
    public bool IsMatch(PostEnvelope envelope) => rules.IsMatch(envelope) || IsInPair(envelope);

    /// <summary>Whether the model tagged the post an event under <c>style-fashion</c> at <see cref="MinConfidence"/> or
    /// above.</summary>
    internal static bool IsInPair(PostEnvelope envelope) =>
        HasModelTag(envelope, PostTagsConstants.TypeTagPrefix + Wanted.SubjectType)
        && HasModelTag(envelope, PostTagsConstants.DomainTagPrefix + Wanted.Domain);

    private static bool HasModelTag(PostEnvelope envelope, string key) =>
        envelope.Tags.Any(tag => tag.TierLevel == ExtractionTierLevel.SmallModel && tag.Tag == key && tag.Score >= MinConfidence);
}
