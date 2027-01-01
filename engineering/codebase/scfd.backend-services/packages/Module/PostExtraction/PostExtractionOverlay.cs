using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Represents the event format, first occurrence and current-event flag of a stored extraction.</summary>
internal sealed record StoredEventExtraction(
    string? Format,
    EventOccurrence? First,
    bool IsIdentifyingCurrentEvent)
{
    /// <summary>Reads the stored columns, or returns null when no answer exists.</summary>
    /// <param name="exists">Whether a done answer exists.</param>
    /// <param name="format">The answer's <c>formatType</c>.</param>
    /// <param name="first">The answer's first occurrence as JSON, or null.</param>
    /// <param name="isIdentifyingCurrentEvent">Whether the answer names the post's event.</param>
    internal static StoredEventExtraction? Read(
        bool exists,
        string? format,
        string? first,
        bool isIdentifyingCurrentEvent = false)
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

/// <summary>Writes the event kind, the post kind of an identified event and estimated dates.</summary>
internal static class PostExtractionOverlay
{
    /// <summary>Applies the event kind and, where the readers leave them open, the post kind and dates.</summary>
    /// <remarks>An absent, empty or <c>unsure</c> format names no kind; the kind needs no occurrence.</remarks>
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

    /// <summary>Returns the event kind a stored <c>formatType</c> names, or null when it names none.</summary>
    internal static string? FormatTypeOf(string? format)
    {
        return format is { Length: > 0 } and not "unsure" ? format : null;
    }

    private static PostDate Estimate(
        DateRoleType role,
        string value,
        EventOccurrence occurrence)
    {
        return new()
        {
            RoleType = role, Value = value, PrecisionLevel = occurrence.PrecisionLevel, Raw = occurrence.Evidence, CertaintyType = DateCertaintyType.Estimated,
        };
    }
}
