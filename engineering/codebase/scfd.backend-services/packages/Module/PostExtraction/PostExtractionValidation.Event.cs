using System.Globalization;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Checks an event answer: its dates, prices, registration, languages and fashion details.</summary>
internal static partial class PostExtractionValidation
{
    /// <summary>Checks an <c>extract-event</c> answer.</summary>
    internal static ValidatedExtraction ValidateEvent(
        ExtractEventAnswer answer,
        ExtractionCorpus corpus,
        ExtractionTags tags)
    {
        var flags = ModelFlags(answer.Flags);
        var name = new EventName(Text(answer.Name?.En, 200, "name", flags) ?? "", Text(answer.Name?.Original, 200, "name", flags));

        var occurrences = new List<EventOccurrence>();
        foreach (var occurrence in answer.Occurrences ?? [])
        {
            if (occurrences.Count >= 20 || occurrence is null)
                break;
            if (Evidence(occurrence.Evidence, corpus, "occurrences", flags) is not { } evidence)
                continue;
            if (!IsDate(occurrence.Starts, occurrence.PrecisionLevel))
            {
                flags.Add(new("occurrences", BadDate, Clip(occurrence.Starts, 40)));
                continue;
            }

            string? ends = occurrence.Ends;
            if (ends is not null && (!IsDate(ends, occurrence.PrecisionLevel) || string.CompareOrdinal(ends, occurrence.Starts) < 0))
            {
                flags.Add(new("occurrences", BadDate, Clip(ends, 40)));
                ends = null;
            }

            if (occurrence.CertaintyType == DateCertaintyType.Stated && !IsDateQuoted(evidence, occurrence.Starts, ends, occurrence.PrecisionLevel, corpus))
            {
                flags.Add(new("occurrences", DateNotQuoted, Clip(occurrence.Starts, 40)));
                continue;
            }

            occurrences.Add(occurrence with { Ends = ends, Evidence = evidence });
        }

        var prices = new List<EventPrice>();
        foreach (var price in answer.Prices ?? [])
        {
            if (prices.Count >= 10 || price is null)
                break;

            if (Price(price.Amount, price.Evidence, corpus, "prices", flags) is { } evidence)
                prices.Add(new(price.Amount, Currency(price.Currency), Text(price.Label, 80, "prices", flags), evidence));
        }

        var registration = answer.Registration ?? new EventRegistration(null, null, null);
        registration = new(Date(registration.Opens, corpus, "registration.opens", flags),
            Date(registration.Deadline, corpus, "registration.deadline", flags), Link(registration.Link, flags));

        var participation = (answer.Participation ?? []).Distinct().ToList();
        Unsure(participation.Contains(EventParticipationType.Unsure), "participation", flags);
        Unsure(answer.FormatType == EventFormatType.Unsure, "formatType", flags);
        Unsure(answer.Status == EventStatus.Unsure, "status", flags);

        FashionDetails? fashion = null;
        if (answer.Fashion is { } details && IsUnder(tags.Primary, PostExtractionConstants.FashionDomain))
        {
            var segments = (details.Segments ?? []).Distinct().ToList();
            var exhibitors = (details.ExhibitorProfile ?? []).Distinct().ToList();
            Unsure(segments.Contains(FashionSegmentType.Unsure), "fashion.segments", flags);
            Unsure(exhibitors.Contains(FashionExhibitorType.Unsure), "fashion.exhibitorProfile", flags);
            Unsure(details.AudienceType == FashionAudienceType.Unsure, "fashion.audienceType", flags);
            fashion = new(segments, Slugs(details.GarmentCategories, "fashion.garmentCategories", flags), exhibitors, details.AudienceType);
        }

        var place = answer.Place ?? new EventPlace(null, null, null);
        var normalizedPlace = new EventPlace(Text(place.Venue, 120, "place", flags), Text(place.City, 80, "place", flags),
            Text(place.Country, 80, "place", flags));
        var relation = Relation(answer.Relation, flags);
        var languages = ValidateEventLanguages(answer.Languages, corpus, flags);
        var quotes = answer.FieldEvidence;

        string? KeepQuote(string? quote, string field)
        {
            return string.IsNullOrWhiteSpace(quote) ? null : Evidence(quote, corpus, field, flags);
        }

        var fieldEvidence = quotes is null ? null : new EventFieldEvidence(
            name.En.Length > 0 || name.Original is not null ? KeepQuote(quotes.Name, "name") : null,
            normalizedPlace is { Venue: not null } or { City: not null } or { Country: not null }
                ? KeepQuote(quotes.Place, "place") : null,
            answer.FormatType == EventFormatType.Unsure ? null : KeepQuote(quotes.FormatType, "formatType"),
            answer.AccessType == EventAccessType.Unknown ? null : KeepQuote(quotes.AccessType, "accessType"),
            answer.Status == EventStatus.Unsure ? null : KeepQuote(quotes.Status, "status"));
        var validated = answer with
        {
            Name = name,
            EditionLabel = Text(answer.EditionLabel, 40, "editionLabel", flags),
            Occurrences = occurrences,
            Place = normalizedPlace,
            Organizer = Text(answer.Organizer, 160, "organizer", flags),
            Prices = prices,
            Registration = registration,
            Participation = participation,
            Relation = relation,
            Fashion = fashion,
            Languages = languages.Count > 0 ? languages : null,
            FieldEvidence = fieldEvidence is { Name: null, Place: null, FormatType: null, AccessType: null, Status: null }
                ? null : fieldEvidence,
            Flags = [.. flags.Take(MaxFlags)],
        };
        return new(JsonSerializer.SerializeToElement(validated, EvidenceWire.Options), Name(relation.RoleType), validated.Flags);
    }

    private static List<EventLanguage> ValidateEventLanguages(
        IReadOnlyList<EventLanguage>? claims,
        ExtractionCorpus corpus,
        List<PostTagsFlag> flags)
    {
        var languages = new List<EventLanguage>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var claim in claims ?? [])
        {
            if (claim is null)
                continue;
            if (LanguageCode(claim.Code) is not { } code)
            {
                flags.Add(new("languages", InvalidLanguage, null));
                continue;
            }

            if (!codes.Contains(code) && Evidence(claim.Evidence, corpus, "languages", flags) is { } evidence)
            {
                codes.Add(code);
                languages.Add(new(code, evidence));
            }
        }

        return languages;
    }

    private static string? LanguageCode(string? raw)
    {
        string? code = raw?.Trim();

        if (code is not { Length: >= 2 and <= 63 } || code.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
            return null;

        try
        {
            var culture = CultureInfo.GetCultureInfo(code);
            return culture.TwoLetterISOLanguageName is "und" or "mul" or "mis" or "zxx" || culture.Name.Length == 0
                ? null : culture.Name;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private static EvidencedDate? Date(
        EvidencedDate? date,
        ExtractionCorpus corpus,
        string field,
        List<PostTagsFlag> flags)
    {
        if (date is null || Evidence(date.Evidence, corpus, field, flags) is not { } evidence)
            return null;
        if (!IsDate(date.Value, date.PrecisionLevel))
        {
            flags.Add(new(field, BadDate, Clip(date.Value, 40)));
            return null;
        }
        if (!IsDateQuoted(evidence, date.Value, null, date.PrecisionLevel, corpus))
        {
            flags.Add(new(field, DateNotQuoted, Clip(date.Value, 40)));
            return null;
        }

        return date with { Evidence = evidence };
    }

    private static string? Link(string? link, List<PostTagsFlag> flags)
    {
        if (string.IsNullOrWhiteSpace(link))
            return null;
        if (link.Length <= 500 && Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return uri.ToString();

        flags.Add(new("registration.link", "not a web link", null));
        return null;
    }

    private static List<string> Slugs(
        IReadOnlyList<string>? values,
        string field,
        List<PostTagsFlag> flags)
    {
        var slugs = new List<string>();
        foreach (var raw in values ?? [])
        {
            if (PostTagsValidation.Slug(raw) is { } slug)
            {
                if (!slugs.Contains(slug) && slugs.Count < 10)
                    slugs.Add(slug);
            }
            else if (!string.IsNullOrWhiteSpace(raw))
                flags.Add(new(field, PostTagsValidation.NotEnglish, Clip(raw.Trim(), 120)));
        }

        return slugs;
    }

    private static string? Currency(string? currency)
    {
        string? code = currency?.Trim().ToUpperInvariant();
        return code is { Length: 3 } && code.All(char.IsAsciiLetterUpper) ? code : null;
    }
}
