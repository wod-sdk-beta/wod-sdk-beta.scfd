using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Scfd.Tests.Shared;

/// <summary>Provides the machine's clock to a test that sets no time of its own.</summary>
public static class SystemUtcClock
{
    /// <summary>Gets the clock over <see cref="TimeProvider.System"/>.</summary>
    public static IUtcClock Instance { get; } = new UtcClock(TimeProvider.System);
}
