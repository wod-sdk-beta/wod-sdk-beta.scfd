namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Defines every PostgreSQL advisory lock of the store: its key and the statements that take it.</summary>
internal static class AdvisoryLocks
{
    private const string SchedulerKey = "hashtextextended('scfd:scheduler',0)";

    private const string PostsKey = "hashtextextended('posts',0)";

    private const string SubjectsKey = "hashtextextended('subjects',0)";

    /// <summary>The first key of the two-key lock on a fetch host; the second is the host key's hash.</summary>
    private const string FetchHostSpace = "239017";

    /// <summary>The key of a content package sync's one lock, taken through the SDK's transaction locks.</summary>
    internal const string ContentPackageSyncKey = "scfd:content-package-sync";

    /// <summary>Serializes run queueing, pipeline edits, pauses and catalog switches until the transaction ends.</summary>
    internal const string LockScheduler = "SELECT pg_advisory_xact_lock(" + SchedulerKey + ")";

    /// <summary>Takes the scheduler lock until the transaction ends, or returns false when another holds it.</summary>
    internal const string TryLockScheduler = "SELECT pg_try_advisory_xact_lock(" + SchedulerKey + ")";

    /// <summary>Serializes post membership and subscription changes in the pool until the transaction ends.</summary>
    internal const string LockPosts = "SELECT pg_advisory_xact_lock(" + PostsKey + ")";

    /// <summary>Serializes subject writes until the transaction ends.</summary>
    internal const string LockSubjects = "SELECT pg_advisory_xact_lock(" + SubjectsKey + ")";

    /// <summary>Waits for a running <c>scfd.ensure_capture_partitions</c>, which takes the same lock, to end.</summary>
    internal const string LockCapturePartitions = "SELECT pg_advisory_xact_lock(hashtextextended('scfd:capture-partitions',0))";

    /// <summary>Locks the fetch host <c>@host</c> until the transaction ends.</summary>
    internal const string LockFetchHost = "SELECT pg_advisory_xact_lock(" + FetchHostSpace + ", hashtext(@host))";

    /// <summary>Locks the fetch host <c>@host</c> for the session, until it is unlocked.</summary>
    internal const string LockFetchHostSession = "SELECT pg_advisory_lock(" + FetchHostSpace + ", hashtext(@host))";

    /// <summary>Releases the session lock on the fetch host <c>$1</c>.</summary>
    internal const string UnlockFetchHostSession = "SELECT pg_advisory_unlock(" + FetchHostSpace + ", hashtext($1))";
}
