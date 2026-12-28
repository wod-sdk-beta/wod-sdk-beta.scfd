namespace WoD.Sdk.Beta.Be.Ai.Answers;

/// <summary>Says what the repair does with a value that is none of its field's choices.</summary>
public enum UnplacedValueMethod
{
    /// <summary>Takes it out: the fallback or null stands in for it, and a list goes on without it.</summary>
    /// <remarks>A required field with no fallback has nothing to put there, so it rejects the answer.</remarks>
    Drop,

    /// <summary>Rejects the whole answer.</summary>
    Reject,

    /// <summary>Leaves it as the model wrote it, for a caller whose own read takes any text.</summary>
    Keep,
}

/// <summary>Holds what the repair of an answer may do.</summary>
public sealed record AnswerRepairOptions
{
    /// <summary>Gets what happens to a value that is none of its field's choices.</summary>
    public required UnplacedValueMethod UnplacedMethod { get; init; }

    /// <summary>Gets the enum members that stand for "not known", the preferred name first; case does not matter.</summary>
    public IReadOnlyList<string> FallbackNames { get; init; } = [];

    /// <summary>Gets other words for an enum's values, each with the wire value it means, per enum type.</summary>
    public IReadOnlyDictionary<Type, IReadOnlyDictionary<string, string>> Aliases { get; init; } =
        new Dictionary<Type, IReadOnlyDictionary<string, string>>();

    /// <summary>Gets the wire names a model may leave out, per record type; the repair adds them as null.</summary>
    public IReadOnlyDictionary<Type, string[]> OptionalMembers { get; init; } = new Dictionary<Type, string[]>();
}
