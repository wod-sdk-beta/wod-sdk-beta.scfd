using System.Globalization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Interprets complete calendar dates recorded for a source post.</summary>
public static class ContentSourcePostDates
{
    private static TimeZoneInfo? _tashkent;

    // Loaded at first need: a host without zone data then fails only on a date that needs it, naming the zone.
    internal static TimeZoneInfo DefaultTimeZone => _tashkent ??= TimeZoneInfo.FindSystemTimeZoneById("Asia/Tashkent");

    /// <summary>Returns a timing label for a post with an event date, or no label for other kinds.</summary>
    public static EventTimingType? Timing(
        ContentSourcePostModel post,
        DateTimeOffset asOf,
        TimeZoneInfo? timeZone = null)
    {
        return post.Type == PostType.Event
            ? Timing(Boundary(post.StartsAt, timeZone), Boundary(post.EndsAt, timeZone, end: true), asOf)
            : null;
    }

    /// <summary>Reads a source's timestamp as a UTC instant; one that names no offset is Tashkent time.</summary>
    public static DateTimeOffset? Instant(string? value)
    {
        // RoundtripKind leaves a value without an offset unspecified, where other styles read it in the host's zone.
        if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var written))
            return null;
        if (written.Kind == DateTimeKind.Unspecified)
            return written.Year is 1 or 9999 ? null : new DateTimeOffset(written, DefaultTimeZone.GetUtcOffset(written)).ToUniversalTime();

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant)
            ? instant.ToUniversalTime()
            : null;
    }

    internal static EventTimingType Timing(
        DateTimeOffset? start,
        DateTimeOffset? end,
        DateTimeOffset asOf)
    {
        if (end <= asOf) return EventTimingType.Finished;
        if (start is null) return EventTimingType.Undated;
        if (start > asOf) return EventTimingType.Upcoming;

        return end is null ? EventTimingType.EndUnknown : EventTimingType.Ongoing;
    }

    internal static DateTimeOffset? Boundary(
        string? value,
        TimeZoneInfo? timeZone,
        bool end = false)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            if (date.Year is 1 or 9999) return null;

            if (end) date = date.AddDays(1);
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(midnight, (timeZone ?? DefaultTimeZone).GetUtcOffset(midnight));
        }

        if (value is not { Length: >= 16 } || value[10] != 'T') return null;

        var time = value.AsSpan(11);

        if (time.EndsWith("Z", StringComparison.OrdinalIgnoreCase) || time.Contains('+') || time.Contains('-'))
            return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant)
                ? instant
                : null;
        if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            || local.Year is 1 or 9999)
            return null;

        return new DateTimeOffset(local, (timeZone ?? DefaultTimeZone).GetUtcOffset(local));
    }
}
