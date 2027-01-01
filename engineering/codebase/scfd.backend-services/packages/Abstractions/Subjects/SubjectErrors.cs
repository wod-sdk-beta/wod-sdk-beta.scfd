using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Holds the error catalogue of the subject reads.</summary>
public static class SubjectErrors
{
    /// <summary>Creates the error for a subject that does not exist.</summary>
    /// <param name="subjectId">The identifier.</param>
    public static AppError SubjectNotFound(Guid subjectId)
    {
        return SubjectErrorTexts.NotFound.ToError(AppErrorType.NotFound, [("subjectId", subjectId)]);
    }

    /// <summary>Creates the error for a cursor that is malformed or belongs to another feed or subject.</summary>
    public static AppError InvalidCursor()
    {
        return SubjectErrorTexts.CursorInvalid.ToError(AppErrorType.Validation);
    }
}
