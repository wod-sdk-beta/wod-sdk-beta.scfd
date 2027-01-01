namespace WoD.Sdk.Beta.Be.Foundation.Time;

/// <summary>Cuts an instant to the precision a <c>timestamptz</c> column keeps.</summary>
public static class DateTimeOffsetExtensions
{
    /// <summary>Cuts an instant down to whole microseconds and keeps its offset.</summary>
    /// <param name="value">The instant.</param>
    /// <returns>The instant, cut down and never rounded up.</returns>
    public static DateTimeOffset ToMicroseconds(this DateTimeOffset value)
    {
        return value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
