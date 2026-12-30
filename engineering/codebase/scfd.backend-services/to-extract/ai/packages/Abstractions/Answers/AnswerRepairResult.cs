namespace WoD.Sdk.Beta.Be.Ai.Answers;

/// <summary>Says what the repair made of an answer.</summary>
public enum AnswerRepairStatus
{
    /// <summary>Every value was a choice already; the answer is as the model wrote it.</summary>
    Accepted,

    /// <summary>The answer was changed, or a value outside its choices was kept.</summary>
    Repaired,

    /// <summary>The answer holds a value that has no place in it, or names a property twice.</summary>
    Rejected,
}

/// <summary>Says what was wrong with a part of an answer.</summary>
public enum AnswerRepairType
{
    /// <summary>The value was none of the field's choices.</summary>
    OutsideChoices,

    /// <summary>The answer's type has no such property; the repair removed it.</summary>
    UnknownProperty,
}

/// <summary>Represents one part of an answer that was lost or doubtful.</summary>
/// <param name="Field">The path in the answer as the model wrote it, such as <c>items[2].color</c>.</param>
/// <param name="Type">What was wrong.</param>
/// <param name="Value">The model's own text, uncut and unchecked; null for an unknown property.</param>
public sealed record AnswerRepairModel(
    string Field,
    AnswerRepairType Type,
    string? Value);

/// <summary>Represents the outcome of a repair.</summary>
/// <remarks>A value only spelled another way, a repeated list value and an added null leave no entry.</remarks>
/// <param name="Status">What the repair made of the answer.</param>
/// <param name="Repairs">Each value outside its choices and each unknown property, in the answer's order.</param>
public sealed record AnswerRepairResult(AnswerRepairStatus Status, IReadOnlyList<AnswerRepairModel> Repairs);
