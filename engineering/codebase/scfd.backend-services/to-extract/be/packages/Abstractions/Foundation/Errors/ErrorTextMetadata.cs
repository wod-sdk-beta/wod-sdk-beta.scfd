using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace WoD.Sdk.Beta.Be.Foundation.Errors;

/// <summary>Holds what an error built from an <see cref="ErrorText"/> carries: its key and its arguments by name.</summary>
/// <remarks>The names are shared per text, so an error adds its values only.</remarks>
internal sealed class ErrorTextMetadata : IReadOnlyDictionary<string, object?>
{
    private const int KeyEntries = 2;

    private readonly string _key;
    private readonly string[] _names;
    private readonly object?[] _values;
    private ReadOnlyDictionary<string, object?>? _problemExtensions;

    /// <summary>Creates the entries of one error, or of a text without arguments, which its errors share.</summary>
    /// <param name="key">The text's key.</param>
    /// <param name="names">The argument names.</param>
    /// <param name="values">The argument values, in the order of the names.</param>
    internal ErrorTextMetadata(
        string key,
        string[] names,
        object?[] values)
    {
        _key = key;
        _names = names;
        _values = values;
    }

    /// <summary>Gets what the problem body repeats, built when one is written.</summary>
    private ReadOnlyDictionary<string, object?> ProblemExtensions => _problemExtensions ??= Extensions().AsReadOnly();

    /// <inheritdoc />
    public int Count => KeyEntries + _names.Length;

    /// <inheritdoc />
    public IEnumerable<string> Keys => this.Select(entry => entry.Key);

    /// <inheritdoc />
    public IEnumerable<object?> Values => this.Select(entry => entry.Value);

    /// <inheritdoc />
    public object? this[string key] => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"The error has no entry '{key}'.");

    /// <inheritdoc />
    public bool ContainsKey(string key)
    {
        return TryGetValue(key, out _);
    }

    /// <inheritdoc />
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out object? value)
    {
        ArgumentNullException.ThrowIfNull(key);

        var index = Array.IndexOf(_names, key);
        if (index >= 0)
        {
            value = _values[index];
            return true;
        }

        value = key switch
        {
            ErrorText.KeyMetadata => _key,
            ErrorText.ProblemExtensionsMetadata => ProblemExtensions,
            _ => null,
        };

        return value is not null;
    }

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        yield return new(ErrorText.KeyMetadata, _key);
        yield return new(ErrorText.ProblemExtensionsMetadata, ProblemExtensions);
        for (var index = 0; index < _names.Length; index++)
            yield return new(_names[index], _values[index]);
    }

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private Dictionary<string, object?> Extensions()
    {
        var extensions = new Dictionary<string, object?>(KeyEntries, StringComparer.Ordinal) { [ErrorText.KeyMetadata] = _key };
        if (_names.Length > 0)
            extensions[ErrorText.ParamsMember] = _names.Zip(_values).ToDictionary(entry => entry.First, entry => ToWire(entry.Second), StringComparer.Ordinal);

        return extensions;
    }

    /// <summary>Returns a value as the body writes it: a number, a word as its key, else the text the sentence shows.</summary>
    private static object? ToWire(object? value)
    {
        return value switch
        {
            null or bool or byte or short or int or long or float or double or decimal => value,
            ErrorText word => word.Key,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
    }
}
