using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Describes the versioned <c>extract-event</c> and <c>extract-listing</c> use cases: their code-owned answer
/// schemas and the prompt variables the pass supplies.</summary>
/// <remarks>
///   - <c>extract-event</c>: <c>name</c> (<c>{en, original}</c>, without year or ordinal), <c>editionLabel</c>,
///     <c>occurrences</c> (<c>[{starts, ends, precision, certainty, evidence}]</c>), <c>place</c>, <c>organizer</c>,
///     <c>format</c>, <c>access</c>, <c>prices</c>, <c>registration</c>, <c>participation</c>, <c>status</c>,
///     <c>relation</c>, <c>fashion</c>, <c>flags</c> and optional <c>languages</c>
///   - <c>extract-listing</c> (schema version 2, <c>ListingAnswer.cs</c>): <c>title</c>, <c>categoryPath</c>, <c>propertyType</c>,
///     <c>invalid</c>, <c>offerType</c>, <c>price</c>, <c>item</c> (building and unit), optional <c>space</c>, <c>furnished</c>, the amenity lists,
///     <c>location</c>, <c>landmarks</c>, <c>author</c> (<c>{kind}</c>, no names or contacts), <c>noAgents</c>, <c>relation</c>,
///     <c>rentalTerms</c> (deposit, advance rent, utilities, minimum stay and commission), the tenant lists, <c>urgent</c>
///     and <c>flags</c>
///   - every date, price, landmark and rental-term claim carries a verbatim <c>evidence</c> quote
/// </remarks>
public static class PostExtractionDefinitions
{
    /// <summary>The user and system template variables the pass supplies to both use cases, by name.</summary>
    public static IReadOnlyList<string> Variables { get; } =
    [
        "title", "text", "sourceCategory", "language", "dates", "place", "prices", "postedAt",
        "subjectType", "domains", "about", "timeframe", "titleEn",
    ];

    /// <summary>The variables only an <c>extract-listing</c> prompt may use: the post's own listing <c>attributes</c> (OLX's
    /// <c>label: value</c> lines, empty for other sources), its Post FollowUp Capture <c>section</c> and the <c>seller</c> category
    /// (<c>business</c> · <c>private</c> · <c>unknown</c>, empty for other sources).</summary>
    public static IReadOnlyList<string> ListingVariables { get; } = ["attributes", "section", "seller"];

    /// <summary>Gets the allowed event format keys and human-readable definitions for extraction and matching prompts.
    /// The keys serialize from the same enum as the extraction schema.</summary>
    public static string EventFormatDefinitions { get; } = string.Join('\n', Enum.GetValues<EventFormatType>().Select(format =>
        $"{JsonSerializer.SerializeToElement(format, EvidenceWire.Options).GetString()} - {Describe(format)}"));

    /// <summary>Returns the variables a use case's prompt may use, including its extra event or listing context.</summary>
    /// <param name="useCase"><c>extract-event</c> or <c>extract-listing</c>.</param>
    public static IReadOnlyList<string> VariablesOf(string useCase) => useCase switch
    {
        PostExtractionConstants.EventUseCase => [.. Variables, "eventFormats"],
        PostExtractionConstants.ListingUseCase => [.. Variables, .. ListingVariables],
        _ => [],
    };

    internal static readonly AnswerNormalizer Normalizer = new(EvidenceWire.Options);

    /// <summary>Gets the JSON schema every <c>extract-event</c> answer must match, as the use case registry stores it.</summary>
    public static string EventSchema { get; } = BuildSchema(typeof(ExtractEventAnswer));

    /// <summary>Gets the JSON schema every <c>extract-listing</c> answer must match, as the use case registry stores it.</summary>
    public static string ListingSchema { get; } = BuildSchema(typeof(ExtractListingAnswer));

    /// <summary>Returns the schema of a use case, or null for another key.</summary>
    /// <param name="useCase"><c>extract-event</c> or <c>extract-listing</c>.</param>
    public static string? OutputSchema(string useCase) => useCase switch
    {
        PostExtractionConstants.EventUseCase => EventSchema,
        PostExtractionConstants.ListingUseCase => ListingSchema,
        _ => null,
    };

    /// <summary>Reads a model answer after <see cref="AnswerNormalizer"/> repaired its enum values and unknown properties
    /// (each repair is a flag in the answer), or returns null when it still does not match the schema's shape.</summary>
    internal static T? Parse<T>(string? output) where T : class
    {
        if (string.IsNullOrWhiteSpace(output))
            return null;

        try
        {
            return JsonSerializer.Deserialize<T>(Normalizer.Normalize(output, typeof(T)), EvidenceWire.ReadOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Describe(EventFormatType format) => format switch
    {
        EventFormatType.Expo => "Large organized showcase with many exhibitors presenting work or products.",
        EventFormatType.TradeFair => "Industry or business fair for exhibitors, buyers and professional trade.",
        EventFormatType.Runway => "A fashion show with a runway or an organized presentation of a collection.",
        EventFormatType.Festival => "A named festival with a program of activities or performances.",
        EventFormatType.Competition => "A judged or scored contest, tournament or competition.",
        EventFormatType.Conference => "An organized forum, summit or conference with professional or educational sessions.",
        EventFormatType.Market => "A market or bazaar where vendors offer goods directly to visitors.",
        EventFormatType.Exhibition => "A curated display of artworks, artifacts or collections.",
        EventFormatType.Workshop => "A hands-on class or session in which participants practice or make something.",
        EventFormatType.Concert => "A scheduled performance primarily centered on live music.",
        EventFormatType.Other => "A recognizable event format outside the available categories, such as a public talk.",
        EventFormatType.Unsure => "There is insufficient evidence to determine the format.",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    private static string BuildSchema(Type answer)
    {
        var options = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };
        var schema = EvidenceWire.Options.GetJsonSchemaAsNode(answer, options).AsObject();
        if (answer == typeof(ExtractEventAnswer))
        {
            schema["properties"]!["languages"]!["description"] =
                "Languages explicitly stated for the event itself. Use BCP 47 codes and quote the wording that states which language the event is conducted in. Omit when unstated. Do not infer from the post's language, locale, location, or event name.";
            schema["properties"]!["fieldEvidence"]!["description"] =
                "For each of name, place, formatType, accessType and status, give a short verbatim quote from the supplied post that supports that field. Leave an entry empty when no quote supports it.";
        }
        else if (answer == typeof(ExtractListingAnswer))
        {
            var space = schema["properties"]!["space"]!.AsObject();
            space["description"] =
                "Advertised use, below-ground level and commercial subtype of the space offered. A below-ground level needs a verbatim quote about the offered unit.";
            // Unknown space or evidence is omitted. Keeping these optional properties non-null avoids extra schema unions.
            space["type"] = "object";
            var levelEvidence = space["properties"]!["levelEvidence"]!.AsObject();
            levelEvidence["type"] = "string";
            levelEvidence.Remove("default");
            schema["properties"]!["price"]!["properties"]!["basisType"]!["description"] =
                "Set to per-square-meter for an evidenced rate per square metre. Omit for a whole-unit amount.";
        }

        return schema.ToJsonString();
    }
}

/// <summary>Represents the extracted facts of an event.</summary>
internal sealed record ExtractEventAnswer(
    EventName Name,
    string? EditionLabel,
    IReadOnlyList<EventOccurrence> Occurrences,
    EventPlace Place,
    string? Organizer,
    EventFormatType FormatType,
    EventAccessType AccessType,
    IReadOnlyList<EventPrice> Prices,
    EventRegistration Registration,
    IReadOnlyList<EventParticipationType> Participation,
    EventStatus Status,
    SubjectRelation Relation,
    FashionDetails? Fashion,
    IReadOnlyList<PostTagsFlag> Flags)
{
    /// <summary>Gets the languages explicitly stated for the event, with their source quotes.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EventLanguage>? Languages { get; init; }

    /// <summary>Gets source quotes for the event's summary fields.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EventFieldEvidence? FieldEvidence { get; init; }
}

/// <summary>Represents the source quotes for an event's summary.</summary>
internal sealed record EventFieldEvidence(string? Name, string? Place, string? FormatType, string? AccessType, string? Status);

/// <summary>Represents a stated language of the event itself.</summary>
internal sealed record EventLanguage(string Code, string Evidence);

/// <summary>Represents the event's canonical name without year or ordinal, in English and as the source writes it.</summary>
internal sealed record EventName(string En, string? Original);

/// <summary>Represents an event occurrence with the precision, certainty and evidence of its dates.</summary>
internal sealed record EventOccurrence(string Starts, string? Ends, DatePrecisionLevel PrecisionLevel, DateCertaintyType CertaintyType, string Evidence);

/// <summary>Represents where the event takes place.</summary>
internal sealed record EventPlace(string? Venue, string? City, string? Country);

/// <summary>Refers to what kind of event it is.</summary>
internal enum EventFormatType
{
    Expo,
    [JsonStringEnumMemberName("trade-fair")] TradeFair,
    Runway,
    Festival,
    Competition,
    Conference,
    Market,
    Exhibition,
    Workshop,
    Concert,
    Other,
    Unsure,
}

/// <summary>Refers to how one gets in.</summary>
internal enum EventAccessType { Free, Ticketed, Application, Unknown }

/// <summary>Represents a stated price: an amount (none for a price stated without one), its currency, what it buys and the
/// quote it comes from.</summary>
internal sealed record EventPrice(decimal? Amount, string? Currency, string? Label, string Evidence);

/// <summary>Represents registration: when it opens, its deadline and where to apply.</summary>
internal sealed record EventRegistration(EvidencedDate? Opens, EvidencedDate? Deadline, string? Link);

/// <summary>Represents a proposed date with its precision and source evidence.</summary>
internal sealed record EvidencedDate(string Value, DatePrecisionLevel PrecisionLevel, string Evidence);

/// <summary>Refers to who can take part.</summary>
internal enum EventParticipationType { Exhibitor, Visitor, Contestant, Speaker, Unsure }

/// <summary>Refers to the event's state as the post tells it.</summary>
internal enum EventStatus { Scheduled, Cancelled, Postponed, Held, Unsure }

/// <summary>Represents a post's relation to its subject and the updates it reports.</summary>
internal sealed record SubjectRelation(SubjectRoleType RoleType, [property: JsonPropertyName("changes")] IReadOnlyList<SubjectPostUpdateType> Updates,
    RelationStatus? Status);

/// <summary>Refers to the new status an update announces.</summary>
internal enum RelationStatus
{
    Cancelled,
    Postponed,
    [JsonStringEnumMemberName("sold-out")] SoldOut,
    Withdrawn,
}

/// <summary>Represents the fashion block, filled only when the post's primary domain is under <c>style-fashion</c>.</summary>
internal sealed record FashionDetails(
    IReadOnlyList<FashionSegmentType> Segments,
    IReadOnlyList<string> GarmentCategories,
    IReadOnlyList<FashionExhibitorType> ExhibitorProfile,
    FashionAudienceType AudienceType);

/// <summary>Refers to a fashion segment the event covers.</summary>
internal enum FashionSegmentType { Apparel, Textile, Accessories, Jewelry, Footwear, Handmade, Beauty, Unsure }

/// <summary>Refers to who exhibits or shows.</summary>
internal enum FashionExhibitorType { Designers, Brands, Manufacturers, Suppliers, Retailers, Artisans, Students, Unsure }

/// <summary>Refers to whom the event is for.</summary>
internal enum FashionAudienceType { Trade, Consumer, Mixed, Unknown, Unsure }
