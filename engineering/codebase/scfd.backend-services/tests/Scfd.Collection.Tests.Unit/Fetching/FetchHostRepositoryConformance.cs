using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using Xunit;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>The conformance suite every <see cref="IFetchHostRepository"/> passes, the store's tier included.</summary>
public abstract class FetchHostRepositoryConformance
{
    private const string Host = "conformance.example";
    private static readonly DateTimeOffset Until = new(2026, 10, 27, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the repository under test, which holds no state at the start of a case.</summary>
    protected abstract IFetchHostRepository Repository { get; }

    [Theory]
    [InlineData(ChallengeType.CaptchaTurnstile)]
    [InlineData(ChallengeType.GeoBlock)]
    [InlineData(null)]
    public async Task SaveAsync_ShouldKeepThePauseAndItsKind_ForTheNextLease(ChallengeType? kind)
    {
        await SaveAsync(state => (state.PausedUntil, state.PauseReason, state.PauseChallengeType) = (Until, "Challenge", kind));

        var read = await ReadAsync();

        (read.PausedUntil, read.PauseReason, read.PauseChallengeType).Should().Be((Until, "Challenge", kind));
    }

    [Fact]
    public async Task SaveAsync_ShouldKeepNoKind_WhenThePauseWasCleared()
    {
        await SaveAsync(state => (state.PausedUntil, state.PauseReason, state.PauseChallengeType) = (Until, "Blocked", ChallengeType.GeoBlock));
        await SaveAsync(state => (state.PausedUntil, state.PauseReason, state.PauseChallengeType) = (null, null, null));

        var read = await ReadAsync();

        (read.PausedUntil, read.PauseReason, read.PauseChallengeType).Should().Be(((DateTimeOffset?)null, (string?)null, (ChallengeType?)null));
    }

    private async Task SaveAsync(Action<FetchHostState> change)
    {
        await using var lease = await Repository.AcquireAsync(Host, CancellationToken.None);
        change(lease.State);
        await lease.SaveAsync(CancellationToken.None);
    }

    private async Task<FetchHostState> ReadAsync()
    {
        await using var lease = await Repository.AcquireAsync(Host, CancellationToken.None);

        return lease.State;
    }
}
