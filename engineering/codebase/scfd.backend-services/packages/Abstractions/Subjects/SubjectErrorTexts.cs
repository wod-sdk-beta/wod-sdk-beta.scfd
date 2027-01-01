using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Holds the error texts of the subject reads and corrections.</summary>
public static class SubjectErrorTexts
{
    /// <summary>Holds the text for an unknown subject.</summary>
    public static readonly ErrorText NotFound = new("subjects.not_found", "No subject has the id {subjectId}.");

    /// <summary>Holds the text for an unknown subject the sentence does not name.</summary>
    public static readonly ErrorText NotFoundUnnamed = new("subjects.not_found_unnamed", "Subject not found.");

    /// <summary>Holds the text for a cursor that is malformed or of another list.</summary>
    public static readonly ErrorText CursorInvalid = new("subjects.cursor_invalid",
        "The cursor is malformed or belongs to a different feed or subject.");

    /// <summary>Holds the text for a cursor sent with a search by name.</summary>
    public static readonly ErrorText CursorWithQuery = new("subjects.cursor_with_query",
        "A search by name has one page and takes no cursor.");

    /// <summary>Holds the text for an unknown subject type.</summary>
    public static readonly ErrorText TypeUnknown = new("subjects.type_unknown", "The type is event or listing.");

    /// <summary>Holds the text for an unknown relation role.</summary>
    public static readonly ErrorText RoleUnknown = new("subjects.role_unknown", "The role is one of {Roles}.");

    /// <summary>Holds the text for a search text of a wrong length.</summary>
    public static readonly ErrorText QueryLength = new("subjects.query_length",
        "The query must be 1 to {MaxLength} characters.");

    /// <summary>Holds the text for a year outside its bounds.</summary>
    public static readonly ErrorText YearOutOfRange = new("subjects.year_out_of_range",
        "The year must be between {From} and {To}.");

    /// <summary>Holds the text for a domain that is no taxonomy key.</summary>
    public static readonly ErrorText DomainMalformed = new("subjects.domain_malformed",
        "The domain is a taxonomy key such as style-fashion.");

    /// <summary>Holds the text for a calendar without its window.</summary>
    public static readonly ErrorText CalendarDaysMissing = new("subjects.calendar_days_missing",
        "The calendar takes from and to, as yyyy-MM-dd.");

    /// <summary>Holds the text for a calendar window that ends before it starts.</summary>
    public static readonly ErrorText CalendarReversed = new("subjects.calendar_reversed",
        "The window's last day must not come before its first.");

    /// <summary>Holds the text for a calendar window that is too long.</summary>
    public static readonly ErrorText CalendarTooLong = new("subjects.calendar_too_long",
        "The window spans at most {MaxDays} days after its first day.");

    /// <summary>Holds the text for a backfill on a host that resolves no subjects.</summary>
    public static readonly ErrorText ResolutionDisabled = new("subjects.resolution_disabled",
        "Enable Scfd:Subjects:Enabled so the worker resolves what a backfill queues.");

    /// <summary>Holds the text for a subject merged into itself.</summary>
    public static readonly ErrorText MergeSelf = new("subjects.merge_self", "A subject cannot merge into itself.");

    /// <summary>Holds the text for a subject kept apart from itself.</summary>
    public static readonly ErrorText SplitSelf = new("subjects.split_self",
        "A subject cannot be kept apart from itself.");

    /// <summary>Holds the text for a merge of two subject types.</summary>
    public static readonly ErrorText TypesDiffer = new("subjects.types_differ", "Only subjects of one type merge.");

    /// <summary>Holds the text for a merge of a pair that stays apart.</summary>
    public static readonly ErrorText KeptApart = new("subjects.kept_apart", "The subjects are kept apart.");

    /// <summary>Holds the text for a post that changed since its resolution was queued.</summary>
    public static readonly ErrorText PostContentMoved = new("subjects.post_content_moved",
        "The post's content moved on since it was queued.");

    /// <summary>Holds the text for a post not extracted yet.</summary>
    public static readonly ErrorText PostNotExtracted = new("subjects.post_not_extracted",
        "Extract the post first: its current title and text have no done extraction answer.");

    /// <summary>Holds the text for a pair of which one subject is unknown.</summary>
    public static readonly ErrorText PairNotFound = new("subjects.pair_not_found", "Both subjects must exist.");

    /// <summary>Holds the text for a merge or split of a merged subject.</summary>
    public static readonly ErrorText AlreadyMerged = new("subjects.already_merged",
        "A merged subject takes no further merge or split.");
}
