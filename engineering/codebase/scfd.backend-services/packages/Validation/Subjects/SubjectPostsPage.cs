namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents which of a subject's posts a caller asks for, as sent.</summary>
/// <param name="Year">The year the posts are about, or null.</param>
/// <param name="Role">The relation role by name, or blank.</param>
/// <param name="Limit">The page size.</param>
internal sealed record SubjectPostsPage(
    int? Year,
    string? Role,
    int Limit);
