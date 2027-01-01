using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Selects what <see cref="OcharoFashionFilter"/> selects, plus events the model tagged as fashion.</summary>
/// <remarks>The key stays <see cref="FilterKey"/>, which stored subscriptions reference.</remarks>
public sealed class OcharoRelevanceFilter : IDeliveryPostFilter
{
    /// <summary>The stable subscription filter key.</summary>
    public const string FilterKey = "ocharo-relevance-v1";

    /// <summary>Holds the minimum accepted confidence score for a model tag.</summary>
    public const double MinConfidence = 0.5;

    /// <summary>Gets Ocharo's pair: an event under <c>style-fashion</c>.</summary>
    public static PostExtractionWant Wanted { get; } = new() { SubjectType = "event", Domain = "style-fashion" };

    private readonly OcharoFashionFilter _rules = new();

    /// <inheritdoc />
    public string Key => FilterKey;

    /// <inheritdoc />
    public bool IsMatch(PostEnvelope envelope)
    {
        return _rules.IsMatch(envelope) || IsInPair(envelope);
    }

    /// <summary>Whether the model tagged the post an event under <c>style-fashion</c> with enough confidence.</summary>
    internal static bool IsInPair(PostEnvelope envelope)
    {
        return HasModelTag(envelope, PostTagsConstants.TypeTagPrefix + Wanted.SubjectType)
            && HasModelTag(envelope, PostTagsConstants.DomainTagPrefix + Wanted.Domain);
    }

    private static bool HasModelTag(PostEnvelope envelope, string key)
    {
        return envelope.Tags.Any(tag => tag.TierLevel == ExtractionTierLevel.SmallModel && tag.Tag == key && tag.Score >= MinConfidence);
    }
}
