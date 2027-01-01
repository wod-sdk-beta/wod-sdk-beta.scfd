using System.Globalization;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Holds what resolution and a merge do to the data-only subject and occurrence entities.</summary>
internal static class SubjectEntityRules
{
    /// <summary>Adds a name to the aliases unless it is the canonical name or already there; twenty at most.</summary>
    internal static void AddAlias(SubjectEntity subject, string? alias)
    {
        string? name = SubjectJson.Clip(alias?.Trim(), 300);

        if (string.IsNullOrEmpty(name) || string.Equals(name, subject.Name, StringComparison.OrdinalIgnoreCase)
            || subject.Aliases.Contains(name, StringComparer.OrdinalIgnoreCase) || subject.Aliases.Count >= 20)
            return;

        subject.Aliases.Add(name);
        string key = SubjectNames.Key(name);
        if (key.Length > 0 && key != subject.NameKey && !subject.AliasKeys.Contains(key))
            subject.AliasKeys.Add(key);
    }

    /// <summary>Moves the subject's seen window to include a post's first sighting and last change.</summary>
    internal static void Seen(SubjectEntity subject, SubjectPost post)
    {
        if (post.FirstSeenAt < subject.FirstSeenAt)
            subject.FirstSeenAt = post.FirstSeenAt;
        if (post.LastUpdatedAt > subject.LastSeenAt)
            subject.LastSeenAt = post.LastUpdatedAt;
    }

    /// <summary>Gets the last day the occurrence covers: its end, else its start at its precision.</summary>
    internal static DateOnly Last(OccurrenceEntity occurrence)
    {
        return occurrence.Ends ?? SubjectDates.Cover(occurrence.Starts, occurrence.Precision);
    }

    /// <summary>Returns the occurrence's dates as one JSON value for its history.</summary>
    internal static JsonObject Dates(OccurrenceEntity occurrence)
    {
        return new()
        {
            ["starts"] = SubjectDates.Format(occurrence.Starts),
            ["ends"] = occurrence.Ends is { } ends ? SubjectDates.Format(ends) : null,
            ["precision"] = occurrence.Precision, ["certainty"] = occurrence.Certainty,
        };
    }

    /// <summary>Records a change in the occurrence's history with its post, then marks it changed.</summary>
    internal static void Record(
        OccurrenceEntity occurrence,
        OccurrenceChanges changes,
        string field,
        JsonNode? from,
        JsonNode? to,
        Guid? postId,
        DateTimeOffset at)
    {
        occurrence.History.Add(new JsonObject
        {
            ["field"] = field, ["from"] = from?.DeepClone(), ["to"] = to?.DeepClone(), ["postId"] = postId?.ToString("D"),
            ["at"] = at.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        });
        changes.Change(occurrence);
    }

    /// <summary>Returns the values a run's field had before each change that a post told.</summary>
    internal static IEnumerable<JsonNode?> Earlier(OccurrenceEntity row, string field)
    {
        return row.History.Where(entry => SubjectJson.Text(entry, "field") == field && entry!["isRetold"] is null).Select(entry => entry!["from"]);
    }
}
