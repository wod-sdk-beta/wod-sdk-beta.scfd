using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

namespace Scfd.Tests.Unit.Delivery;

public sealed class DeliveryPostFiltersTests
{
    private static readonly PostEnvelope Envelope = new()
    {
        Extraction = new ExtractionStamp { NormVersion = "fixture", RulesVersion = "fixture" },
    };

    [Fact]
    public void Evaluate_ShouldLogAThrowingFilterOncePerKeyPerMinute_AndStayUndecided()
    {
        // The throttle is shared by every owner in the process, so this test keeps a key of its own.
        string key = $"throwing-{Guid.NewGuid():N}";
        var clock = new ManualClock();
        var logger = new RecordingLogger();
        var filters = new DeliveryPostFilters([new ThrowingFilter(key)], logger, clock);

        filters.IsPassing(key, Envelope).Should().BeNull("a filter that throws decides nothing");
        filters.IsMatch(key, Envelope).Should().BeFalse("an undecided post is not admitted");
        clock.Advance(TimeSpan.FromSeconds(59));
        filters.IsPassing(key, Envelope).Should().BeNull();

        var warning = logger.Entries.Should().ContainSingle().Which;
        warning.Level.Should().Be(LogLevel.Warning);
        warning.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("fixture failure");
        warning.Message.Should().Contain(key);

        var otherOwner = new RecordingLogger();
        new DeliveryPostFilters([new ThrowingFilter(key)], otherOwner, clock).IsPassing(key, Envelope).Should().BeNull();
        otherOwner.Entries.Should().BeEmpty("another owner within the same minute shares the key's throttle");

        clock.Advance(TimeSpan.FromSeconds(1));
        filters.IsPassing(key, Envelope).Should().BeNull();
        logger.Entries.Should().HaveCount(2, "a minute later the same failure is logged again");
    }

    [Fact]
    public void Evaluate_ShouldNotLog_WhenTheFilterDecides()
    {
        string key = $"deciding-{Guid.NewGuid():N}";
        var logger = new RecordingLogger();
        var filters = new DeliveryPostFilters([new DecidingFilter(key)], logger, new ManualClock());

        filters.IsPassing(key, Envelope).Should().BeTrue();
        filters.IsPassing(null, Envelope).Should().BeTrue();
        filters.IsPassing($"unregistered-{Guid.NewGuid():N}", Envelope).Should().BeNull("an absent filter decides nothing either");
        logger.Entries.Should().BeEmpty();
    }

    private sealed class ThrowingFilter(string key) : IDeliveryPostFilter
    {
        public string Key => key;

        public bool IsMatch(PostEnvelope envelope) => throw new InvalidOperationException("fixture failure");
    }

    private sealed class DecidingFilter(string key) : IDeliveryPostFilter
    {
        public string Key => key;

        public bool IsMatch(PostEnvelope envelope) => true;
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => now;

        internal void Advance(TimeSpan by) => now += by;
    }

    private sealed class RecordingLogger : ILogger
    {
        internal List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception, formatter(state, exception)));
    }
}
