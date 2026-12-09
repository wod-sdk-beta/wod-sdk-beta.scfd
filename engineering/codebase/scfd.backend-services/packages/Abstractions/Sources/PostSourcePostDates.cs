using System.Globalization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Interprets complete calendar dates recorded for a source post.</summary>
public static class PostSourcePostDates
{
    internal static readonly TimeZoneInfo DefaultTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tashkent");

    /// <summary>Returns a timing label for a post with an event date, or no label for other kinds.</summary>
    public static EventTimingType? Timing(PostSourcePostModel post, DateTimeOffset asOf, TimeZoneInfo? timeZone = null) =>
        post.Type == PostType.Event
            ? Timing(Boundary(post.StartsAt, timeZone), Boundary(post.EndsAt, timeZone, end: true), asOf)
            : null;

    internal static EventTimingType Timing(DateTimeOffset? start, DateTimeOffset? end, DateTimeOffset asOf)
    {
        if (end <= asOf) return EventTimingType.Finished;
        if (start is null) return EventTimingType.Undated;
        if (start > asOf) return EventTimingType.Upcoming;

        return end is null ? EventTimingType.EndUnknown : EventTimingType.Ongoing;
    }

    internal static DateTimeOffset? Boundary(string? value, TimeZoneInfo? timeZone, bool end = false)
    {
        var zone = timeZone ?? DefaultTimeZone;

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            if (date.Year is 1 or 9999) return null;

            if (end) date = date.AddDays(1);
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight));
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

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
