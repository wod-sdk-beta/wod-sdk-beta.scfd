namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Holds the names the Layer 2 extraction shares with hosts, prompts and the subject layer.</summary>
public static class PostExtractionConstants
{
    /// <summary>The versioned AI use case that parses an event post; also its post work kind.</summary>
    public const string EventUseCase = "extract-event";

    /// <summary>The versioned AI use case that parses a listing post; also its post work kind.</summary>
    public const string ListingUseCase = "extract-listing";

    /// <summary>The subject type <see cref="EventUseCase"/> serves, as <c>post-tags</c> names it.</summary>
    public const string EventType = "event";

    /// <summary>The subject type <see cref="ListingUseCase"/> serves, as <c>post-tags</c> names it.</summary>
    public const string ListingType = "listing";

    /// <summary>Holds the maximum number of extractions one backfill queues.</summary>
    public const int MaxBackfill = 100_000;

    /// <summary>The host configuration section of <see cref="PostExtractionOptions"/>.</summary>
    public const string SectionName = "Scfd:Processing:Extraction";

    /// <summary>The model route used when the host names none.</summary>
    public const string DefaultModel = "anthropic/claude-haiku-5-5";

    /// <summary>The taxonomy key whose primary domain fills the event answer's <c>fashion</c> block.</summary>
    public const string FashionDomain = "style-fashion";

    /// <summary>The taxonomy key whose primary domain, on a rent offer, fills <c>rentalTerms</c>.</summary>
    public const string RealEstateDomain = "real-estate";

    /// <summary>Gets both use cases, event first.</summary>
    public static IReadOnlyList<string> UseCases { get; } = [EventUseCase, ListingUseCase];

    /// <summary>Returns the use case that serves a subject type, or null for any other.</summary>
    /// <param name="subjectType">The subject type, as <c>post-tags</c> names it.</param>
    public static string? UseCaseFor(string? subjectType)
    {
        return subjectType switch
        {
            EventType => EventUseCase,
            ListingType => ListingUseCase,
            _ => null,
        };
    }

    /// <summary>Returns the use cases that done tags rule out for a post; an event's tags rule out none.</summary>
    /// <param name="subjectType">The subject type, as <c>post-tags</c> names it.</param>
    internal static string[] RuledOutBy(string subjectType)
    {
        return UseCaseFor(subjectType) switch
        {
            EventUseCase => [],
            ListingUseCase => [EventUseCase],
            _ => [EventUseCase, ListingUseCase],
        };
    }
}
