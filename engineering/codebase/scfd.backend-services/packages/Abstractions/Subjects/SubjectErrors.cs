using WoW.Two.Sdk.Beta.Be.Foundation.Errors;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Holds the error catalogue of the subject reads.</summary>
public static class SubjectErrors
{
    /// <summary>Creates the error for a malformed request.</summary>
    /// <param name="message">What is malformed.</param>
    public static AppError Invalid(string message) => AppErrorFactory.Validation(message);

    /// <summary>Creates the error for a subject the container does not hold.</summary>
    /// <param name="subjectId">The identifier.</param>
    public static AppError SubjectNotFound(Guid subjectId) => AppErrorFactory.NotFound($"No subject has the id {subjectId} in this container.");

    /// <summary>Creates the error for a cursor that is malformed or belongs to another feed or subject.</summary>
    public static AppError InvalidCursor() => AppErrorFactory.Validation("The cursor is malformed or belongs to a different container or subject.");
}
