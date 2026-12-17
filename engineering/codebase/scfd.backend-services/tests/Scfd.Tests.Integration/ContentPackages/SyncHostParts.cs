using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Holds the doubles and recorders a sync host was built with.</summary>
/// <param name="Clock">The clock the host's rows are stamped with.</param>
/// <param name="Files">The in-memory Files store behind both brokers.</param>
/// <param name="FileStore">The counted store lookups.</param>
/// <param name="FileUploads">The counted uploads.</param>
/// <param name="Events">The recorded log events.</param>
/// <param name="Sql">The recorded statements.</param>
/// <param name="Reading">What the probe hook saw before the commit.</param>
/// <param name="LostCommit">The interceptor that fails a commit after the server accepted it.</param>
internal sealed record SyncHostParts(
    FakeTimeProvider Clock,
    InMemoryFiles Files,
    ScriptedFileStore FileStore,
    ScriptedFileUploads FileUploads,
    SyncEventRecorder Events,
    SqlRecorder Sql,
    ProbeSyncHook.Reading Reading,
    LostCommitInterceptor LostCommit);
