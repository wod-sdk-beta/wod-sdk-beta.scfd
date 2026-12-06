using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

/// <summary>Refers to what a subject change feed event reports.</summary>
public enum SubjectEventType
{
    /// <summary>Refers to a new subject.</summary>
    [JsonStringEnumMemberName("subject.created")]
    SubjectCreated,

    /// <summary>Refers to a changed subject.</summary>
    [JsonStringEnumMemberName("subject.updated")]
    SubjectUpdated,

    /// <summary>Refers to a subject merged into another.</summary>
    [JsonStringEnumMemberName("subject.merged")]
    SubjectMerged,

    /// <summary>Refers to a subject split in two.</summary>
    [JsonStringEnumMemberName("subject.split")]
    SubjectSplit,

    /// <summary>Refers to a new occurrence.</summary>
    [JsonStringEnumMemberName("occurrence.added")]
    OccurrenceAdded,

    /// <summary>Refers to a changed occurrence.</summary>
    [JsonStringEnumMemberName("occurrence.updated")]
    OccurrenceUpdated,

    /// <summary>Refers to a predicted occurrence confirmed.</summary>
    [JsonStringEnumMemberName("occurrence.confirmed")]
    OccurrenceConfirmed,

    /// <summary>Refers to a predicted occurrence.</summary>
    [JsonStringEnumMemberName("occurrence.predicted")]
    OccurrencePredicted,

    /// <summary>Refers to a removed occurrence.</summary>
    [JsonStringEnumMemberName("occurrence.removed")]
    OccurrenceRemoved,
}
