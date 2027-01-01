namespace WoD.Sdk.Beta.Be.Ai.Answers;

/// <summary>Holds the values an answer may give for one field and finds the one a model meant.</summary>
/// <remarks>Letter case, spaces, <c>-</c> and <c>_</c> do not matter.</remarks>
public sealed class AnswerChoices
{
    private readonly HashSet<string> _allowed;
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <summary>Creates the choices.</summary>
    /// <param name="values">The allowed values, as the answer writes them.</param>
    /// <param name="aliases">Other words, each with the allowed value it means; a value's own spelling wins.</param>
    /// <param name="fallback">The allowed value that stands for "not known", or null when there is none.</param>
    /// <exception cref="ArgumentException">An alias or the fallback names a value that is not allowed.</exception>
    public AnswerChoices(
        IReadOnlyCollection<string> values,
        IReadOnlyDictionary<string, string> aliases,
        string? fallback)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(aliases);
        if (aliases.Values.FirstOrDefault(value => !values.Contains(value)) is { } unknown)
            throw new ArgumentException($"An alias means '{unknown}', which is not an allowed value.", nameof(aliases));
        if (fallback is not null && !values.Contains(fallback))
            throw new ArgumentException($"The fallback '{fallback}' is not an allowed value.", nameof(fallback));

        foreach (var (alias, value) in aliases)
            _values[Key(alias)] = value;
        _allowed = new HashSet<string>(values, StringComparer.Ordinal);
        // Values such as "1-1" and "11" share a key: a third spelling of it could mean either, so it means none.
        foreach (var spelled in _allowed.GroupBy(Key, StringComparer.Ordinal).Where(group => group.Count() == 1))
            _values[spelled.Key] = spelled.First();
        Fallback = fallback;
    }

    /// <summary>Gets the allowed value that stands for "not known"; null when there is none.</summary>
    public string? Fallback { get; }

    /// <summary>Returns the allowed value a text spells, or null for none.</summary>
    /// <param name="text">The model's text.</param>
    public string? Match(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return _allowed.Contains(text) ? text : _values.GetValueOrDefault(Key(text));
    }

    private static string Key(string text)
    {
        return string.Concat(text.Where(character => character is not ('-' or '_') && !char.IsWhiteSpace(character))).ToLowerInvariant();
    }
}
