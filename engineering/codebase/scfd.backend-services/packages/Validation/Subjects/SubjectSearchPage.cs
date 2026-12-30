namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents what a caller asks of the subject search, as sent.</summary>
/// <param name="SearchText">The name to search for, or blank.</param>
/// <param name="Year">The year to keep, or null.</param>
/// <param name="Type">The subject type by name, or blank.</param>
/// <param name="Domain">The taxonomy key, or blank.</param>
/// <param name="Limit">The page size.</param>
/// <param name="Cursor">The cursor a previous page returned, or blank.</param>
internal sealed record SubjectSearchPage(
    string? SearchText,
    int? Year,
    string? Type,
    string? Domain,
    int Limit,
    string? Cursor);
