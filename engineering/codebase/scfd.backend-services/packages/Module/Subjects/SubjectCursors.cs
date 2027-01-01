using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Encodes the opaque cursors of the subject reads: the change feed and a subject's posts.</summary>
internal static class SubjectCursors
{
    /// <summary>Encodes a change feed position.</summary>
    internal static string Feed(ulong transactionId, long rowId)
    {
        return PageTokenMapper.Encode([transactionId, rowId]);
    }

    /// <summary>Decodes a change feed position; an empty cursor is the start. False when malformed.</summary>
    internal static bool TryFeed(
        string? cursor,
        out ulong transactionId,
        out long rowId)
    {
        transactionId = 0;
        rowId = 0;

        if (string.IsNullOrEmpty(cursor))
            return true;
        if (!PageTokenMapper.TryDecode(cursor, [typeof(ulong), typeof(long)], out var keys)
            || keys[0] is not ulong transaction || keys[1] is not long row || row < 0)
            return false;

        (transactionId, rowId) = (transaction, row);
        return true;
    }

    /// <summary>Encodes the position after a post of a subject's newest-first list.</summary>
    internal static string Posts(
        Guid subjectId,
        Guid postId,
        string sortKey)
    {
        return PageTokenMapper.Encode([subjectId, postId, sortKey]);
    }

    /// <summary>Decodes a subject's posts position (empty is the start); false if malformed or foreign.</summary>
    internal static bool TryPosts(
        Guid subjectId,
        string? cursor,
        out string? sortKey,
        out Guid postId)
    {
        sortKey = null;
        postId = Guid.Empty;

        if (string.IsNullOrEmpty(cursor))
            return true;
        if (!PageTokenMapper.TryDecode(cursor, [typeof(Guid), typeof(Guid), typeof(string)], out var keys)
            || keys[0] is not Guid owner || owner != subjectId || keys[1] is not Guid post
            || keys[2] is not string { Length: > 0 } key || key.Contains('\0'))
            return false;

        (sortKey, postId) = (key, post);
        return true;
    }
}
