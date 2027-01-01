using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Encodes the opaque cursor of the newest-first subject list.</summary>
internal static class SubjectListCursor
{
    /// <summary>Encodes the position after a subject of the list.</summary>
    /// <param name="lastSeenAt">When a post last bound to the subject.</param>
    /// <param name="subjectId">The subject.</param>
    internal static string Encode(DateTimeOffset lastSeenAt, Guid subjectId)
    {
        return PageTokenMapper.Encode([lastSeenAt, subjectId]);
    }

    /// <summary>Decodes a position; an empty cursor is the start. False when malformed or of another list.</summary>
    /// <param name="cursor">The cursor as sent.</param>
    /// <param name="lastSeenAt">When a post last bound to the subject the page starts after; null at the start.</param>
    /// <param name="subjectId">The subject the page starts after.</param>
    internal static bool TryDecode(
        string? cursor,
        out DateTimeOffset? lastSeenAt,
        out Guid subjectId)
    {
        lastSeenAt = null;
        subjectId = Guid.Empty;

        if (string.IsNullOrEmpty(cursor))
            return true;
        if (!PageTokenMapper.TryDecode(cursor, [typeof(DateTimeOffset), typeof(Guid)], out var keys)
            || keys[0] is not DateTimeOffset seen || keys[1] is not Guid subject)
            return false;

        // The store takes timestamptz parameters in UTC only.
        (lastSeenAt, subjectId) = (seen.ToUniversalTime(), subject);
        return true;
    }
}
