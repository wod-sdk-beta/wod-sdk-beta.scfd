using System.Text.Json;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Maps an event answer to the name keys, facts, label, place and status its subject and runs keep.</summary>
internal static class EventAnswerMapper
{
    /// <summary>Returns the keys of the names an answer gives the event.</summary>
    internal static string[] Keys(ExtractEventAnswer answer)
    {
        return [.. new[] { SubjectNames.Key(SubjectJson.Clean(answer.Name?.En)), SubjectNames.Key(SubjectJson.Clean(answer.Name?.Original)) }
            .Where(key => key.Length > 0).Distinct()];
    }

    /// <summary>Returns the event's facts without occurrences, relation, flags, status or evidence quotes.</summary>
    internal static JsonObject Facts(ExtractEventAnswer answer)
    {
        var facts = JsonSerializer.SerializeToNode(answer, EvidenceWire.Options) as JsonObject ?? new JsonObject();
        foreach (var key in new[] { "occurrences", "relation", "flags", "status", "editionLabel" })
            facts.Remove(key);
        if (answer.Languages is { Count: > 0 } languages)
            facts["languages"] = JsonSerializer.SerializeToNode(languages.Select(language => language.Code));
        StripEvidence(facts);
        return facts;
    }

    /// <summary>Returns an edition's label as a run keeps it, or null when the answer names none.</summary>
    internal static string? Label(string? editionLabel)
    {
        return SubjectJson.Clip(SubjectJson.Clean(editionLabel), 40);
    }

    /// <summary>Returns an answer's place as an occurrence keeps it, or null when it names nothing.</summary>
    internal static JsonObject? Place(EventPlace? place)
    {
        if (place is null || SubjectJson.Clean(place.Venue) is null && SubjectJson.Clean(place.City) is null && SubjectJson.Clean(place.Country) is null)
            return null;

        return new JsonObject
        {
            ["venue"] = SubjectJson.Clean(place.Venue), ["city"] = SubjectJson.Clean(place.City), ["country"] = SubjectJson.Clean(place.Country)
        };
    }

    /// <summary>Returns the occurrence status an answer's status names.</summary>
    internal static OccurrenceStatus Status(EventStatus status)
    {
        return status switch
        {
            EventStatus.Scheduled => OccurrenceStatus.Scheduled,
            EventStatus.Cancelled => OccurrenceStatus.Cancelled,
            EventStatus.Postponed => OccurrenceStatus.Postponed,
            EventStatus.Held => OccurrenceStatus.Held,
            _ => OccurrenceStatus.Unknown,
        };
    }

    private static void StripEvidence(JsonNode? node)
    {
        if (node is JsonObject json)
        {
            json.Remove("evidence");
            foreach (var (_, value) in json.ToList())
                StripEvidence(value);
        }
        else if (node is JsonArray array)
            foreach (var value in array)
                StripEvidence(value);
    }
}
