using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Represents the event format, first occurrence and current-event flag of a stored extraction.</summary>
internal sealed record StoredEventExtraction(string? Format, EventOccurrence? First, bool IsIdentifyingCurrentEvent)
{
    /// <summary>Reads the stored columns, or returns null when no answer exists.</summary>
    /// <param name="exists">Whether a done answer exists.</param>
    /// <param name="format">The answer's <c>formatType</c>.</param>
    /// <param name="first">The answer's first occurrence as JSON, or null.</param>
    /// <param name="isIdentifyingCurrentEvent">Whether the current answer names an event the post announces, updates or reports on.</param>
    internal static StoredEventExtraction? Read(bool exists, string? format, string? first, bool isIdentifyingCurrentEvent = false)
    {
        if (!exists)
            return null;

        EventOccurrence? occurrence = null;
        if (first is not null)
        {
            try
            {
                occurrence = JsonSerializer.Deserialize<EventOccurrence>(first, EvidenceWire.ReadOptions);
            }
            catch (JsonException)
            {
                occurrence = null;
            }
        }

        return new(format, occurrence, isIdentifyingCurrentEvent);
    }
}

/// <summary>Writes the event kind the answer's format names, fills an unknown post kind for an identified, dated event and
/// adds estimated dates when the post states no start.</summary>
/// <remarks>A stated start always wins: the readers' dates are resolved first, so a later capture that states one
/// replaces the estimate on its next resolve. The end follows the same rule on its own.</remarks>
internal static class PostExtractionOverlay
{
    /// <summary>Applies the event kind, and the post kind and date evidence where the source reading leaves them open.</summary>
    /// <remarks><see cref="PostEnvelope.FormatType"/> is the answer's <c>formatType</c> as stored; an absent, empty or
    /// <c>unsure</c> format names none. It needs no occurrence.</remarks>
    internal static PostEnvelope Apply(PostEnvelope resolved, StoredEventExtraction? stored)
    {
        if (FormatTypeOf(stored?.Format) is { } kind)
            resolved = resolved with { FormatType = kind };

        if (stored?.First is not { Starts.Length: > 0 } occurrence)
            return resolved;

        if (resolved.Type is null && stored.IsIdentifyingCurrentEvent)
            resolved = resolved with { Type = PostType.Event };

        if (resolved.Dates.Any(date => date.RoleType == DateRoleType.Start))
            return resolved;

        var dates = resolved.Dates.ToList();
        dates.Add(Estimate(DateRoleType.Start, occurrence.Starts, occurrence));
        if (occurrence.Ends is { Length: > 0 } ends && !resolved.Dates.Any(date => date.RoleType == DateRoleType.End))
            dates.Add(Estimate(DateRoleType.End, ends, occurrence));

        return resolved with { Dates = dates };
    }

    /// <summary>Returns the event kind a stored <c>formatType</c> names, or null for none, an empty one or <c>unsure</c>.</summary>
    internal static string? FormatTypeOf(string? format) => format is { Length: > 0 } and not "unsure" ? format : null;

    private static PostDate Estimate(DateRoleType role, string value, EventOccurrence occurrence) => new()
    {
        RoleType = role, Value = value, PrecisionLevel = occurrence.PrecisionLevel, Raw = occurrence.Evidence, CertaintyType = DateCertaintyType.Estimated,
    };
}
