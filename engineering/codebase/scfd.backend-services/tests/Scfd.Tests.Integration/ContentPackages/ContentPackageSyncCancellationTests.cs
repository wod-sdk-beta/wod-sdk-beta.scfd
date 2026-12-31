using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>A start cancelled inside the sync commits nothing.</summary>
public sealed class ContentPackageSyncCancellationTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldCommitNothingAndReportNoCommitOutcome_WhenTheStartIsCancelledBeforeTheCommit()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        using var start = new CancellationTokenSource();
        // The last hook runs after every write, so the commit is the next step.
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock,
            configure: services => services.AddSingleton<IContentPackageSyncHook>(new CancellingHook(start)));

        var sync = () => host.SyncAsync(start.Token);

        await sync.Should().ThrowAsync<OperationCanceledException>();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().BeEmpty();
        host.Eligible.Ids.Should().BeEmpty();
        host.Parts.Events.SyncEvents.Should().BeEmpty("a commit that never started has no unknown outcome to reconcile");
    }

    /// <summary>Cancels the start and accepts the writes, as a hook that ignores the token does.</summary>
    private sealed class CancellingHook(CancellationTokenSource start) : IContentPackageSyncHook
    {
        public async Task<Result> OnAppliedAsync(ContentPackageSyncSummary summary, CancellationToken cancellationToken = default)
        {
            await start.CancelAsync();

            return Result.Ok();
        }
    }
}
