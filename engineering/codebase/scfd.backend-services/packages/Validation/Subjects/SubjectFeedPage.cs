namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents which changes of the subject feed a caller asks for, as sent.</summary>
/// <param name="Type">The subject type by name, or blank.</param>
/// <param name="Domain">The taxonomy key, or blank.</param>
/// <param name="Limit">The page size.</param>
internal sealed record SubjectFeedPage(
    string? Type,
    string? Domain,
    int Limit);
