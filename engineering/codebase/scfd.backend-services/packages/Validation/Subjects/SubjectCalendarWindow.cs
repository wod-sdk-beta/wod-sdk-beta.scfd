namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents the calendar window a caller asks for, as sent.</summary>
/// <param name="From">The first day, or null when not sent.</param>
/// <param name="To">The last day, or null when not sent.</param>
/// <param name="Type">The subject type by name, or blank.</param>
/// <param name="Domain">The taxonomy key, or blank.</param>
internal sealed record SubjectCalendarWindow(
    DateOnly? From,
    DateOnly? To,
    string? Type,
    string? Domain);
