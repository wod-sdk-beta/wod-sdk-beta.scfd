namespace WoD.Sdk.Beta.Be.Foundation.Time;

/// <summary>Provides the current UTC instant and the time elapsed since a timestamp.</summary>
public interface IUtcClock
{
    /// <summary>Gets the current instant at offset zero, cut down to whole microseconds.</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>Gets a timestamp that <see cref="GetElapsedTime"/> measures from.</summary>
    /// <returns>The timestamp.</returns>
    long GetTimestamp();

    /// <summary>Gets the time elapsed since a timestamp.</summary>
    /// <param name="startingTimestamp">A value <see cref="GetTimestamp"/> returned.</param>
    /// <returns>The elapsed time.</returns>
    TimeSpan GetElapsedTime(long startingTimestamp);
}
