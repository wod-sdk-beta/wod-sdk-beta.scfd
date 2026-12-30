namespace WoD.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>States an application deadline as a reader recorded it; the engine parses the date.</summary>
/// <param name="Date">The stated date; one that is no date gives the post no deadline.</param>
/// <param name="Raw">The source's own wording; blank keeps the date as written.</param>
/// <param name="Status">Whether the call takes applications, as the source states it.</param>
public sealed record ApplicationDeadline(
    string? Date,
    string? Raw,
    CallStatus Status);
