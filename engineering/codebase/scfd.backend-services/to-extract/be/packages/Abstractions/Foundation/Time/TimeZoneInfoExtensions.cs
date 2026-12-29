namespace WoD.Sdk.Beta.Be.Foundation.Time;

/// <summary>Reads a time zone's local times as instants.</summary>
public static class TimeZoneInfoExtensions
{
    /// <summary>Gets the first instant at which a zone's clocks show a local time.</summary>
    /// <remarks>A local time that a clock change skips gives the first valid minute after the gap.</remarks>
    /// <param name="zone">The time zone.</param>
    /// <param name="local">The local date and time in <paramref name="zone"/>; its kind is ignored.</param>
    /// <returns>The instant, at offset zero.</returns>
    public static DateTimeOffset FirstInstantAt(this TimeZoneInfo zone, DateTime local)
    {
        ArgumentNullException.ThrowIfNull(zone);

        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        // The larger offset of a repeated time is the earlier instant.
        TimeSpan offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);

        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
