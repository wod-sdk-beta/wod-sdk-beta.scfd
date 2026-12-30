using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace WoD.Sdk.Beta.Be.Foundation.Errors;

/// <summary>Represents the text of one error: its stable key, its default text and its text in other languages.</summary>
/// <remarks>Described in <c>errors.md</c>.</remarks>
public sealed class ErrorText : IFormattable
{
    /// <summary>Holds the <see cref="AppError.Metadata"/> entry that names an error's key.</summary>
    public const string KeyMetadata = "messageKey";

    /// <summary>Holds the member of a problem body that carries the text's arguments by name.</summary>
    public const string ParamsMember = "params";

    /// <summary>Holds the <see cref="AppError.Metadata"/> entry whose values the problem body repeats.</summary>
    public const string ProblemExtensionsMetadata = "problemExtensions";

    /// <summary>Holds the metadata names an argument cannot take, because the problem body or its headers read them.</summary>
    private static readonly string[] ReservedNames = [KeyMetadata, ParamsMember, ProblemExtensionsMetadata, "retryAfter", "wwwAuthenticate"];

    private readonly CompositeFormat _format;
    private readonly string[] _arguments;
    private readonly ErrorTextMetadata _metadata;
    private readonly LocalizableText _sentence;

    /// <summary>Declares an error text.</summary>
    /// <param name="key">The stable key, such as <c>orders.not_found</c>.</param>
    /// <param name="text">The default text, with <c>{name}</c> or <c>{name:format}</c> where an argument goes.</param>
    /// <param name="translations">The template by language, such as <c>ru</c>; it may use plural forms.</param>
    /// <exception cref="ArgumentException">The default text holds a brace that opens no plain argument.</exception>
    public ErrorText(
        string key,
        string text,
        IReadOnlyDictionary<string, string> translations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(translations);

        Key = key;
        Text = text;
        Translations = translations;
        (_format, _arguments) = Parse(key, text);
        _metadata = new ErrorTextMetadata(key, [], []);
        _sentence = new LocalizableText(text, key, null);
    }

    /// <summary>Gets the stable key, which the problem body carries as <c>messageKey</c>.</summary>
    public string Key { get; }

    /// <summary>Gets the default text, as declared.</summary>
    public string Text { get; }

    /// <summary>Gets the template by language.</summary>
    public IReadOnlyDictionary<string, string> Translations { get; }

    /// <summary>Gets the argument names of the default text, in the order they first appear.</summary>
    public IReadOnlyList<string> Arguments => _arguments;

    /// <summary>Builds an error whose text takes no argument.</summary>
    /// <param name="type">The error's type.</param>
    /// <param name="member">The calling member; the compiler supplies it.</param>
    /// <param name="file">The calling file; the compiler supplies it.</param>
    /// <param name="line">The calling line; the compiler supplies it.</param>
    /// <exception cref="ArgumentException">The text takes arguments.</exception>
    public AppError ToError(
        AppErrorType type,
        [CallerMemberName] string member = "",
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
    {
        if (_arguments.Length > 0)
            ThrowArgumentMismatch();

        return AppError.Of(type, Text, _metadata, member, file, line);
    }

    /// <summary>Builds an error with the text's named arguments.</summary>
    /// <param name="type">The error's type.</param>
    /// <param name="arguments">One value per argument of the text, in any order.</param>
    /// <param name="member">The calling member; the compiler supplies it.</param>
    /// <param name="file">The calling file; the compiler supplies it.</param>
    /// <param name="line">The calling line; the compiler supplies it.</param>
    /// <exception cref="ArgumentException">The names are not exactly those the text takes.</exception>
    public AppError ToError(
        AppErrorType type,
        ReadOnlySpan<(string Name, object? Value)> arguments,
        [CallerMemberName] string member = "",
        [CallerFilePath] string file = "",
        [CallerLineNumber] int line = 0)
    {
        var message = Fill(arguments, out var values);

        return AppError.Of(type, message, new ErrorTextMetadata(Key, _arguments, values), member, file, line);
    }

    /// <summary>Returns the sentence of a text that takes no argument, for a place that keeps no error.</summary>
    /// <exception cref="ArgumentException">The text takes arguments.</exception>
    public LocalizableText ToText()
    {
        if (_arguments.Length > 0)
            ThrowArgumentMismatch();

        return _sentence;
    }

    /// <summary>Builds the sentence with the text's named arguments, for a place that keeps no error.</summary>
    /// <param name="arguments">One value per argument of the text, in any order.</param>
    /// <exception cref="ArgumentException">The names are not exactly those the text takes.</exception>
    public LocalizableText ToText(ReadOnlySpan<(string Name, object? Value)> arguments)
    {
        var message = Fill(arguments, out var values);
        var named = new Dictionary<string, object?>(values.Length, StringComparer.Ordinal);
        for (var index = 0; index < values.Length; index++)
            named[_arguments[index]] = values[index];

        return new LocalizableText(message, Key, named);
    }

    /// <summary>Returns the default text, as declared.</summary>
    public override string ToString() => Text;

    /// <inheritdoc />
    /// <remarks>A text without arguments can be the argument of another one and is then read in its language.</remarks>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        for (var culture = formatProvider as CultureInfo; culture is { Name.Length: > 0 }; culture = culture.Parent)
        {
            if (Translations.TryGetValue(culture.Name, out var translation))
                return translation;
        }

        return Text;
    }

    /// <summary>Returns whether an entry of an error's metadata is not one of its text's arguments.</summary>
    internal static bool IsReserved(string name) => ReservedNames.Contains(name, StringComparer.Ordinal);

    /// <summary>Fills the default text and returns the values in the order of its arguments.</summary>
    private string Fill(ReadOnlySpan<(string Name, object? Value)> arguments, out object?[] values)
    {
        if (arguments.Length != _arguments.Length)
            ThrowArgumentMismatch();

        values = new object?[_arguments.Length];
        for (var index = 0; index < values.Length; index++)
            values[index] = ValueOf(arguments, _arguments[index]);

        return string.Format(CultureInfo.InvariantCulture, _format, values);
    }

    private object? ValueOf(ReadOnlySpan<(string Name, object? Value)> arguments, string name)
    {
        foreach (var (candidate, value) in arguments)
        {
            if (string.Equals(candidate, name, StringComparison.Ordinal))
                return value;
        }

        ThrowArgumentMismatch();
        return null;
    }

    [DoesNotReturn]
    private void ThrowArgumentMismatch() => throw new ArgumentException(
        _arguments.Length == 0 ? $"The error text '{Key}' takes no argument." : $"The error text '{Key}' takes exactly: {string.Join(", ", _arguments)}.");

    /// <summary>Turns the named arguments of a text into the positions of a composite format, once per text.</summary>
    private static (CompositeFormat Format, string[] Arguments) Parse(string key, string text)
    {
        List<string> names = [];
        var format = new StringBuilder(text.Length);
        var index = 0;

        while (index < text.Length)
        {
            var open = text.AsSpan(index).IndexOfAny('{', '}');
            if (open < 0)
                break;

            open += index;
            var close = text[open] == '{' ? text.IndexOf('}', open) : -1;
            var token = close < 0 ? string.Empty : text[(open + 1)..close];
            var colon = token.IndexOf(':', StringComparison.Ordinal);
            var name = colon < 0 ? token : token[..colon];
            if (!IsName(name) || IsReserved(name))
                throw new ArgumentException($"The default text of '{key}' takes plain {{name}} or {{name:format}} arguments only.", nameof(text));

            var position = names.IndexOf(name);
            if (position < 0)
            {
                position = names.Count;
                names.Add(name);
            }

            format.Append(text, index, open - index).Append('{').Append(position.ToString(CultureInfo.InvariantCulture));
            format.Append(token, name.Length, token.Length - name.Length).Append('}');
            index = close + 1;
        }

        format.Append(text, index, text.Length - index);

        return (CompositeFormat.Parse(format.ToString()), [.. names]);
    }

    private static bool IsName(string name) => name.Length > 0 && char.IsAsciiLetter(name[0]) && name.All(char.IsAsciiLetterOrDigit);
}
