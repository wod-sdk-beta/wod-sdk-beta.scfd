using System.Reflection;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Testing.Architecture;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit.Architecture;

/// <summary>Checks the event id rules on this assembly's own events, one table per case.</summary>
public sealed partial class EventIdTestBaseTests
{
    private const string Sound = """
        # Sample

        | Range | Not the table |
        |---|---|
        | 1-9999 | other numbers |

        ### Event ids

        | Range | Area | Retired |
        |---|---|---|
        | 1000-1099 | Orders | 1003, 1010-1012 |
        | 2000 | Stock | — |

        ## Next

        | 3000-3099 | not under the heading | - |
        """;

    [Fact]
    public void Facts_ShouldPass_WhenEveryIdIsAllocatedOnce()
    {
        var tests = new Tests(Sound, typeof(SoundLog));

        tests.Events_ShouldEachHaveAnExplicitId();
        tests.EventIds_ShouldBeUnique();
        tests.EventIds_ShouldFallInAnAllocatedRange();
        tests.EventIds_ShouldNotReuseARetiredId();
        tests.AllocatedRanges_ShouldNotOverlap();
    }

    [Fact]
    public void Facts_ShouldNameEachOffender()
    {
        var tests = new Tests(Sound, typeof(BrokenLog));

        Fails(tests.Events_ShouldEachHaveAnExplicitId, "*BrokenLog.LogUnnumbered");
        Fails(tests.EventIds_ShouldBeUnique, "*1001: *BrokenLog.LogOnce, *BrokenLog.LogTwice");
        Fails(tests.EventIds_ShouldFallInAnAllocatedRange, "*2001: *BrokenLog.LogOutside*3000: *BrokenLog.LogElsewhere");
        Fails(tests.EventIds_ShouldNotReuseARetiredId, "*1003: *BrokenLog.LogRetired*1011: *BrokenLog.LogRetiredRange");
    }

    [Fact]
    public void AllocatedRanges_ShouldFail_WhenTwoShareAnId()
    {
        var tests = new Tests(Sound.Replace("| 2000 |", "| 1099 - 2000 |", StringComparison.Ordinal), typeof(SoundLog));

        Fails(tests.AllocatedRanges_ShouldNotOverlap, "*1000-1099 and 1099-2000");
    }

    [Fact]
    public void Facts_ShouldFail_WhenThereIsNothingToRead()
    {
        Fails(new Tests(Sound, typeof(EventIdTestBaseTests)).EventIds_ShouldBeUnique, "*holds no * method*");
        Fails(new Tests("## Event ids\n\nNone yet.", typeof(SoundLog)).EventIds_ShouldNotReuseARetiredId, "*no table row*");
    }

    private static void Fails(Action fact, string message)
    {
        fact.Should().Throw<XunitException>().WithMessage(message);
    }

    // Not public, so xUnit does not run its inherited facts; the tests above call them.
    private sealed class Tests(string document, Type logs) : EventIdTestBase
    {
        protected override IEnumerable<Assembly> Assemblies => [new OneTypeAssembly(logs)];

        protected override string AllocationDocument => document;
    }

    /// <summary>Holds one type, so each case reads only its own events.</summary>
    private sealed class OneTypeAssembly(Type type) : Assembly
    {
        public override Type[] GetTypes()
        {
            return [type];
        }
    }

    private static partial class SoundLog
    {
        [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Placed")]
        internal static partial void LogPlaced(ILogger logger);

        [LoggerMessage(EventId = 2000, Level = LogLevel.Information, Message = "Counted")]
        internal static partial void LogCounted(ILogger logger);
    }

    private static partial class BrokenLog
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "Unnumbered")]
        internal static partial void LogUnnumbered(ILogger logger);

        [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Once")]
        internal static partial void LogOnce(ILogger logger);

#pragma warning disable SYSLIB1006, LOGGEN002 // two events with one id are what the case is about
        [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Twice")]
        internal static partial void LogTwice(ILogger logger);
#pragma warning restore SYSLIB1006, LOGGEN002

        [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "Outside")]
        internal static partial void LogOutside(ILogger logger);

        [LoggerMessage(EventId = 3000, Level = LogLevel.Information, Message = "Elsewhere")]
        internal static partial void LogElsewhere(ILogger logger);

        [LoggerMessage(EventId = 1003, Level = LogLevel.Information, Message = "Retired")]
        internal static partial void LogRetired(ILogger logger);

        [LoggerMessage(EventId = 1011, Level = LogLevel.Information, Message = "Retired range")]
        internal static partial void LogRetiredRange(ILogger logger);
    }
}
