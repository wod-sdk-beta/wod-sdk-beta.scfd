namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

/// <summary>Refers to what a post does for its subject.</summary>
public enum SubjectRoleType
{
    /// <summary>Refers to a post that announces the subject.</summary>
    Announcement,

    /// <summary>Refers to a post that changes something about it.</summary>
    Update,

    /// <summary>Refers to a post that reports on it.</summary>
    Report,

    /// <summary>Refers to a post that mentions it.</summary>
    Mention,

    /// <summary>Refers to a role the model could not tell.</summary>
    Unsure,
}
