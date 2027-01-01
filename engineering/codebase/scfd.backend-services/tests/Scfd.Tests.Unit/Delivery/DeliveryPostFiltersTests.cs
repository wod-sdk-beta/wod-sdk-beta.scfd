using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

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
        var logger = new FakeLogger();
        var filters = new DeliveryPostFilters([new ThrowingFilter(key)], logger, new UtcClock(clock));

        filters.IsPassing(key, Envelope).Should().BeNull("a filter that throws decides nothing");
        filters.IsMatch(key, Envelope).Should().BeFalse("an undecided post is not admitted");
        clock.Advance(TimeSpan.FromSeconds(59));
        filters.IsPassing(key, Envelope).Should().BeNull();

        var warning = logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        warning.Id.Id.Should().Be(1701);
        warning.Level.Should().Be(LogLevel.Warning);
        warning.GetStructuredStateValue("FilterKey").Should().Be(key);
        warning.GetStructuredStateValue("ExceptionType").Should().Be(nameof(InvalidOperationException));
        warning.Exception.Should().BeNull("an exception's message can quote the post");
        warning.Message.Should().NotContain("fixture failure");

        var otherOwner = new FakeLogger();
        new DeliveryPostFilters([new ThrowingFilter(key)], otherOwner, new UtcClock(clock)).IsPassing(key, Envelope).Should().BeNull();
        otherOwner.Collector.GetSnapshot().Should().BeEmpty("another owner within the same minute shares the key's throttle");

        clock.Advance(TimeSpan.FromSeconds(1));
        filters.IsPassing(key, Envelope).Should().BeNull();
        logger.Collector.GetSnapshot().Should().HaveCount(2, "a minute later the same failure is logged again");
    }

    [Fact]
    public void Evaluate_ShouldNotLog_WhenTheFilterDecides()
    {
        string key = $"deciding-{Guid.NewGuid():N}";
        var logger = new FakeLogger();
        var filters = new DeliveryPostFilters([new DecidingFilter(key)], logger, new UtcClock(new ManualClock()));

        filters.IsPassing(key, Envelope).Should().BeTrue();
        filters.IsPassing(null, Envelope).Should().BeTrue();
        filters.IsPassing($"unregistered-{Guid.NewGuid():N}", Envelope).Should().BeNull("an absent filter decides nothing either");
        logger.Collector.GetSnapshot().Should().BeEmpty();
    }

    private sealed class ThrowingFilter(string key) : IDeliveryPostFilter
    {
        public string Key => key;

        public bool IsMatch(PostEnvelope envelope)
        {
            throw new InvalidOperationException("fixture failure");
        }
    }

    private sealed class DecidingFilter(string key) : IDeliveryPostFilter
    {
        public string Key => key;

        public bool IsMatch(PostEnvelope envelope)
        {
            return true;
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        internal void Advance(TimeSpan by)
        {
            _now += by;
        }
    }
}
