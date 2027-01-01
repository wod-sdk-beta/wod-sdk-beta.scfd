using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Reads the days an event post states, and compares them with each other and with the days of a run.</summary>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal static class EventSpans
{
    /// <summary>The rank of a date precise to the day.</summary>
    internal const int DayRank = 2;

    /// <summary>Returns the dates an answer's occurrences state; one without a readable date states none.</summary>
    /// <remarks>Stated days that share a day are one run's, from the first of them to the last.</remarks>
    internal static List<EventSpan> Read(IReadOnlyList<EventOccurrence>? occurrences)
    {
        var spans = new List<EventSpan>();
        foreach (var occurrence in occurrences ?? [])
        {
            if (occurrence is null)
                continue;

            string precision = occurrence.PrecisionLevel.ToString().ToLowerInvariant();

            if (SubjectDates.Parse(occurrence.Starts, precision) is not { } starts)
                continue;

            var ends = SubjectDates.Parse(occurrence.Ends, precision);
            if (ends is { } end && end < starts)
                ends = null;
            Join(spans, new(starts, ends, precision, occurrence.CertaintyType == DateCertaintyType.Stated ? "stated" : "estimated"));
        }

        return spans;
    }

    /// <summary>Adds a span, made one with each it shares a stated day with; a month or a year stays apart.</summary>
    private static void Join(List<EventSpan> spans, EventSpan span)
    {
        int at = spans.Count;
        for (int index = spans.Count - 1; index >= 0; index--)
        {
            var other = spans[index];
            if (!HasDays(span) || !HasDays(other) || !HasOverlap(span, other))
                continue;

            var starts = other.Starts < span.Starts ? other.Starts : span.Starts;
            var last = other.Last > span.Last ? other.Last : span.Last;
            var precision = Rank(other.Precision) < Rank(span.Precision) ? other.Precision : span.Precision;
            span = new(starts, last > starts ? last : null, precision, span.Certainty);
            spans.RemoveAt(at = index);
        }
        spans.Insert(at, span);
    }

    /// <summary>Returns the days a run is on.</summary>
    internal static EventSpan Of(OccurrenceEntity row)
    {
        return new(row.Starts, row.Ends, row.Precision, row.Certainty);
    }

    /// <summary>Reads the dates a history entry holds, or null when it holds none.</summary>
    internal static EventSpan? Of(JsonNode? was)
    {
        return SubjectDates.Parse(SubjectJson.Text(was, "starts"), "day") is not { } starts ? null
            : new(starts, SubjectDates.Parse(SubjectJson.Text(was, "ends"), "day"), SubjectJson.Text(was, "precision")!, SubjectJson.Text(was, "certainty")!);
    }

    /// <summary>Returns the dates a run had before each move.</summary>
    internal static IEnumerable<EventSpan> EarlierDates(OccurrenceEntity row)
    {
        return SubjectEntityRules.Earlier(row, "dates").Select(Of).OfType<EventSpan>();
    }

    /// <summary>Returns the days as one JSON value for a run's history.</summary>
    internal static JsonObject Dates(EventSpan span)
    {
        return new()
        {
            ["starts"] = SubjectDates.Format(span.Starts), ["ends"] = span.Ends is { } ends ? SubjectDates.Format(ends) : null,
            ["precision"] = span.Precision, ["certainty"] = span.Certainty,
        };
    }

    /// <summary>Whether a span states days, as a source wrote them.</summary>
    internal static bool HasDays(EventSpan span)
    {
        return span.IsStated && Rank(span.Precision) >= DayRank;
    }

    /// <summary>Ranks a date's precision, finer higher; <see cref="DayRank"/> is a day.</summary>
    internal static int Rank(string precision)
    {
        return precision switch
        {
            "year" => 0,
            "month" => 1,
            "day" => DayRank,
            _ => DayRank + 1,
        };
    }

    /// <summary>Whether two spans share a day.</summary>
    internal static bool HasOverlap(EventSpan left, EventSpan right)
    {
        return SubjectDates.HasOverlap(left.Starts, left.Last, right.Starts, right.Last, 0);
    }

    /// <summary>Whether a run is on the very days of a span, as precise and as sure.</summary>
    internal static bool IsSame(OccurrenceEntity row, EventSpan span)
    {
        return row.Starts == span.Starts && row.Ends == span.Ends && row.Precision == span.Precision && row.Certainty == span.Certainty;
    }

    /// <summary>Whether a run shares a day with a span.</summary>
    internal static bool IsOverlapping(OccurrenceEntity row, EventSpan span)
    {
        return SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, 0);
    }

    /// <summary>Whether a span states the days of an occurrence, no coarser and no less sure.</summary>
    internal static bool IsStating(EventSpan span, OccurrenceEntity row)
    {
        return IsOverlapping(row, span) && (span.IsStated || row.Certainty != "stated")
            && Math.Min(Rank(span.Precision), DayRank) >= Math.Min(Rank(row.Precision), DayRank);
    }
}
