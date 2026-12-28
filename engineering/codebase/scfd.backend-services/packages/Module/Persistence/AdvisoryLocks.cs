using WoD.Sdk.Beta.Be.Data.Postgres.Locks;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Defines every PostgreSQL advisory lock of the store: its key and the statements that take it.</summary>
internal static class AdvisoryLocks
{
    // A host of another version takes the same lock by the same key: no name or class here ever changes.
    private const int FetchHostClass = 239017;

    /// <summary>The key of a content package sync's one lock, taken through the SDK's transaction locks.</summary>
    internal const string ContentPackageSyncKey = "scfd:content-package-sync";

    /// <summary>Serializes run queueing, pipeline edits, pauses and catalog switches.</summary>
    internal static readonly AdvisoryLockKey Scheduler = AdvisoryLockKey.Named("scfd:scheduler");

    /// <summary>Serializes post membership and subscription changes in the pool.</summary>
    internal static readonly AdvisoryLockKey Posts = AdvisoryLockKey.Named("posts");

    /// <summary>Serializes subject writes.</summary>
    internal static readonly AdvisoryLockKey Subjects = AdvisoryLockKey.Named("subjects");

    /// <summary>The lock <c>scfd.ensure_capture_partitions</c> takes too.</summary>
    internal static readonly AdvisoryLockKey CapturePartitions = AdvisoryLockKey.Named("scfd:capture-partitions");

    /// <summary>Held by the one upgrade preparation that runs, for its session.</summary>
    internal static readonly AdvisoryLockKey PrepareUpgrade = AdvisoryLockKey.InSpace("scfd.sources", "prepare-upgrade");

    /// <summary>Takes the scheduler lock until the transaction ends.</summary>
    internal static readonly string LockScheduler = Scheduler.TransactionLockSql;

    /// <summary>Takes the scheduler lock until the transaction ends, or returns false when another holds it.</summary>
    internal static readonly string TryLockScheduler = Scheduler.TryTransactionLockSql;

    /// <summary>Takes the pool lock until the transaction ends.</summary>
    internal static readonly string LockPosts = Posts.TransactionLockSql;

    /// <summary>Takes the subjects lock until the transaction ends.</summary>
    internal static readonly string LockSubjects = Subjects.TransactionLockSql;

    /// <summary>Waits for a running <c>scfd.ensure_capture_partitions</c> to end.</summary>
    internal static readonly string LockCapturePartitions = CapturePartitions.TransactionLockSql;

    /// <summary>Returns the lock that lets one worker connect to a host at a time.</summary>
    /// <param name="host">The fetch host.</param>
    /// <returns>The host's lock.</returns>
    internal static AdvisoryLockKey FetchHost(string host) => AdvisoryLockKey.InClass(FetchHostClass, host);
}
