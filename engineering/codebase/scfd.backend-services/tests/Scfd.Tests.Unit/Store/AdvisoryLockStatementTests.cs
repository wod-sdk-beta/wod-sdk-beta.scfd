using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Unit.Store;

/// <summary>Two hosts of different versions run side by side, so a lock's statement keeps its key.</summary>
public sealed class AdvisoryLockStatementTests
{
    [Fact]
    public void Statements_ShouldTakeTheKeysEveryVersionTakes()
    {
        string[] statements = [AdvisoryLocks.LockScheduler, AdvisoryLocks.TryLockScheduler, AdvisoryLocks.LockPosts,
            AdvisoryLocks.LockSubjects, AdvisoryLocks.LockCapturePartitions];

        statements.Should().Equal(
            "SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))",
            "SELECT pg_try_advisory_xact_lock(hashtextextended('scfd:scheduler',0))",
            "SELECT pg_advisory_xact_lock(hashtextextended('posts',0))",
            "SELECT pg_advisory_xact_lock(hashtextextended('subjects',0))",
            "SELECT pg_advisory_xact_lock(hashtextextended('scfd:capture-partitions',0))");
    }
}
