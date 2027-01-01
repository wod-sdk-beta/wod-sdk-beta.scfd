using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Capabilities;

public sealed class ContentSourceRequestGateTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 0, 0, 0, TimeSpan.Zero);
    private static readonly FixedClock Time = new();
    private static readonly UtcClock Clock = new(Time);

    [Theory]
    [InlineData(2000, 5000, 5000)]
    [InlineData(10000, 5000, 10000)]
    public async Task Acquire_ShouldReserveTheLongerOfStepFloorAndHostPace(
        int hostDelay,
        int stepDelay,
        int expected)
    {
        var repository = new RecordingFetchHostRepository();
        repository.Lease.State.MinimumDelayMilliseconds = hostDelay;

        await using var reservation = await ContentSourceRequestGate.AcquireAsync(repository, "shared.example", Clock, Time, default,
            TimeSpan.FromMilliseconds(stepDelay));

        reservation.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        repository.Lease.State.NextAllowedAt.Should().Be(Now.AddMilliseconds(expected));
    }

    [Fact]
    public async Task Acquire_ShouldSaveTheReservationAndClearExpiredFailures_WhenTheRequestSucceeds()
    {
        var repository = new RecordingFetchHostRepository();
        repository.Lease.State.MinimumDelayMilliseconds = 5000;
        repository.Lease.State.ConsecutiveFailures = 3;
        repository.Lease.State.PausedUntil = Now.AddSeconds(-1);
        repository.Lease.State.PauseReason = "login_required";

        await using var reservation = await ContentSourceRequestGate.AcquireAsync(repository, "www.instagram.com", Clock, Time, default);

        reservation.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        repository.Host.Should().Be("www.instagram.com");
        repository.Lease.Saves.Should().Be(1);
        repository.Lease.State.NextAllowedAt.Should().Be(Now.AddSeconds(5));

        await reservation.CompleteAsync(FetchOutcomeType.Ok);

        repository.Lease.State.ConsecutiveFailures.Should().Be(0);
        repository.Lease.State.PauseReason.Should().BeNull();
        repository.Lease.State.PausedUntil.Should().BeNull();
        repository.Lease.State.MinimumDelayMilliseconds.Should().Be(5000);
    }

    [Fact]
    public async Task Acquire_ShouldReportRateLimitedWithoutReserving_WhenARetryAfterPauseIsActive()
    {
        var repository = new RecordingFetchHostRepository();
        repository.Lease.State.PausedUntil = Now.AddMinutes(1);
        repository.Lease.State.RetryAfterUntil = Now.AddMinutes(2);
        repository.Lease.State.PauseReason = "rate_limited";

        await using var reservation = await ContentSourceRequestGate.AcquireAsync(repository, "shared.example", Clock, Time, default);

        reservation.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        reservation.RetryAfter.Should().Be(TimeSpan.FromMinutes(2));
        repository.Lease.Saves.Should().Be(0);
    }

    [Fact]
    public async Task Acquire_ShouldReleaseTheHostWithoutMovingItsReservation_WhenCancelled()
    {
        var repository = new RecordingFetchHostRepository();
        repository.Lease.State.NextAllowedAt = Now.AddMinutes(1);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Func<Task> acquire = async () => await ContentSourceRequestGate.AcquireAsync(repository, "shared.example", Clock, Time, cancellation.Token);

        await acquire.Should().ThrowAsync<OperationCanceledException>();
        repository.Lease.IsDisposed.Should().BeTrue();
        repository.Lease.Saves.Should().Be(0);
        repository.Lease.State.NextAllowedAt.Should().Be(Now.AddMinutes(1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(30)]
    public async Task Complete_ShouldRestartThePaceFromTheCompletionInstant(int? cooldownSeconds)
    {
        var repository = new RecordingFetchHostRepository();
        repository.Lease.State.MinimumDelayMilliseconds = 5000;
        var clock = new MovableClock();

        await using var reservation = await ContentSourceRequestGate.AcquireAsync(repository, "shared.example", new UtcClock(clock), clock, default);

        repository.Lease.State.NextAllowedAt.Should().Be(Now.AddSeconds(5));

        // The provider call took two seconds, so the pace restarts from the completion, not from the reservation.
        clock.Advance(TimeSpan.FromSeconds(2));
        await reservation.CompleteAsync(FetchOutcomeType.Ok, cooldownSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null, default);

        repository.Lease.Saves.Should().Be(2);
        repository.Lease.State.NextAllowedAt.Should().Be(Now.AddSeconds(7));
        if (cooldownSeconds is { } cooldown)
            repository.Lease.State.RetryAfterUntil.Should().Be(Now.AddSeconds(2 + cooldown));
        else
            repository.Lease.State.RetryAfterUntil.Should().BeNull();
    }

    [Theory]
    [InlineData(FetchOutcomeType.Ok, null)]
    [InlineData(FetchOutcomeType.RateLimited, 30)]
    public async Task CompleteAsync_ShouldDropTheEarlierPausesKind_WhenTheReadSucceedsOrIsAskedToWait(FetchOutcomeType result, int? cooldownSeconds)
    {
        var repository = new RecordingFetchHostRepository();
        repository.Lease.State.PausedUntil = Now.AddSeconds(-1);
        repository.Lease.State.PauseReason = "blocked";
        repository.Lease.State.PauseChallengeType = ChallengeType.GeoBlock;
        await using var reservation = await ContentSourceRequestGate.AcquireAsync(repository, "shared.example", Clock, Time, default);

        await reservation.CompleteAsync(result, cooldownSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null, default);

        repository.Lease.State.PauseChallengeType.Should().BeNull();
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
    private sealed class MovableClock : TimeProvider
    {
        private DateTimeOffset _now = Now;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        internal void Advance(TimeSpan by)
        {
            _now += by;
        }
    }
    private sealed class RecordingFetchHostRepository : IFetchHostRepository
    {
        internal Lease Lease { get; } = new();
        internal string? Host { get; private set; }
        public Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken)
        {
            Host = host;
            return Task.FromResult<IFetchHostLease>(Lease);
        }
    }
    private sealed class Lease : IFetchHostLease
    {
        public FetchHostState State { get; } = new() { NextAllowedAt = Now };
        internal int Saves { get; private set; }
        internal bool IsDisposed { get; private set; }
        public Task SaveAsync(CancellationToken cancellationToken) { Saves++; return Task.CompletedTask; }

        public Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task SaveValidatorsAsync(
            string url,
            ResponseValidators validators,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask DisposeAsync() { IsDisposed = true; return ValueTask.CompletedTask; }
    }
}
