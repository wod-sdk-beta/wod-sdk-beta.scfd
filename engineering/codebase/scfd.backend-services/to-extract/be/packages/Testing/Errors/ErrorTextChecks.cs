using System.Globalization;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Localization;

namespace WoD.Sdk.Beta.Be.Testing.Errors;

/// <summary>Checks the error texts a package declares.</summary>
public static partial class ErrorTextChecks
{
    /// <summary>Holds the largest count tried for the plural forms of a language.</summary>
    private const int LargestSample = 200;

    /// <summary>Checks that no key is declared twice and that every key has the package's form.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <param name="pattern">The regular expression a key follows.</param>
    /// <returns>One failure per repeated or malformed key.</returns>
    public static IReadOnlyList<string> Keys(IReadOnlyCollection<ErrorText> texts, string pattern)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        return
        [
            .. texts.GroupBy(text => text.Key, StringComparer.OrdinalIgnoreCase).Where(same => same.Count() > 1)
                .Select(same => $"Declare the key '{same.Key}' once: {same.Count()} texts hold it."),
            .. texts.Where(text => !Regex.IsMatch(text.Key, pattern, RegexOptions.CultureInvariant))
                .Select(text => $"Rename the key '{text.Key}': it does not match {pattern}."),
        ];
    }

    /// <summary>Checks that every text has each language, no more, and that none is blank.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <param name="languages">The languages beside the default one, such as <c>ru</c>.</param>
    /// <returns>One failure per missing, unknown or blank translation.</returns>
    public static IReadOnlyList<string> Languages(IReadOnlyCollection<ErrorText> texts, IReadOnlyCollection<string> languages)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(languages);

        return
        [
            .. from text in texts
               from language in languages
               where !text.Translations.TryGetValue(language, out var template) || string.IsNullOrWhiteSpace(template)
               select $"Write '{text.Key}' in '{language}'.",
            .. from text in texts
               from language in text.Translations.Keys
               where !languages.Contains(language, StringComparer.OrdinalIgnoreCase)
               select $"Remove the language '{language}' from '{text.Key}': the package does not answer in it.",
        ];
    }

    /// <summary>Checks that every translation takes exactly the arguments of the default text.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <returns>One failure per translation whose arguments differ.</returns>
    public static IReadOnlyList<string> Arguments(IReadOnlyCollection<ErrorText> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        return
        [
            .. from text in texts
               from translation in text.Translations
               let names = ArgumentsOf(translation.Value)
               where !names.SetEquals(text.Arguments)
               select $"Use the arguments [{string.Join(", ", text.Arguments)}] in '{text.Key}' ({translation.Key}), not [{string.Join(", ", names)}].",
        ];
    }

    /// <summary>Checks that every plural writes a form for each count its language tells apart.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <returns>One failure per plural without a needed form.</returns>
    public static IReadOnlyList<string> Plurals(IReadOnlyCollection<ErrorText> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        return
        [
            .. from text in texts
               from translation in text.Translations
               from Match plural in PluralStart().Matches(translation.Value)
               let written = FormsOf(translation.Value, plural.Index + plural.Length)
               from form in FormsFor(CultureInfo.GetCultureInfo(translation.Key))
               where !written.Contains(form)
               select $"Write the plural form '{form}' of {{{plural.Groups[1].Value}}} in '{text.Key}' ({translation.Key}).",
        ];
    }

    /// <summary>Checks that the template mapper fills every text, and fills the default one as the error does.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <returns>One failure per text or translation that cannot be filled.</returns>
    public static IReadOnlyList<string> Rendering(IReadOnlyCollection<ErrorText> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        List<string> failures = [];
        foreach (var text in texts)
        {
            var arguments = text.Arguments.Select((name, index) => (name, (object?)(index + 2))).ToArray();
            var error = arguments.Length == 0 ? text.ToError(AppErrorType.Validation) : text.ToError(AppErrorType.Validation, arguments);

            if (!MessageTemplateMapper.TryFormat(text.Text, error.Metadata, CultureInfo.InvariantCulture, out var message) || message != error.Message)
                failures.Add($"Fix the default text of '{text.Key}': the template mapper reads it differently.");

            failures.AddRange(text.Translations
                .Where(translation => !MessageTemplateMapper.TryFormat(translation.Value, error.Metadata, CultureInfo.GetCultureInfo(translation.Key), out _))
                .Select(translation => $"Fix '{text.Key}' ({translation.Key}): the template mapper cannot fill it."));
        }

        return failures;
    }

    private static HashSet<string> ArgumentsOf(string template)
    {
        // The text of a plural form opens a brace too; an argument's brace is followed by its name and `}`, `:` or `,`.
        var names = ArgumentStart().Matches(template)
            .Where(match => !IsPluralForm(template, match))
            .Select(match => match.Groups[1].Value);
        return new HashSet<string>(names, StringComparer.Ordinal);
    }

    private static bool IsPluralForm(string template, Match brace) => FormName().IsMatch(template[..brace.Index]) && PluralStart().IsMatch(template[..brace.Index]);

    private static HashSet<string> FormsOf(string template, int start)
    {
        HashSet<string> forms = new(StringComparer.Ordinal);
        var depth = 0;
        var name = start;

        for (var index = start; index < template.Length; index++)
        {
            if (template[index] == '{' && depth++ == 0)
                forms.Add(template[name..index].Trim());

            if (template[index] != '}')
                continue;

            if (depth == 0)
                break;

            if (--depth == 0)
                name = index + 1;
        }

        return forms;
    }

    private static IEnumerable<string> FormsFor(CultureInfo culture) =>
        Enumerable.Range(0, LargestSample).Select(count => MessageTemplateMapper.PluralCategory(count, culture)).Append("other").Distinct(StringComparer.Ordinal);

    [GeneratedRegex(@"\{\s*([A-Za-z][A-Za-z0-9]*)\s*(?=[}:,])")]
    private static partial Regex ArgumentStart();

    [GeneratedRegex(@"\{\s*([A-Za-z][A-Za-z0-9]*)\s*,\s*plural\s*,")]
    private static partial Regex PluralStart();

    [GeneratedRegex(@"(?:=\d+|zero|one|two|few|many|other)\s*$")]
    private static partial Regex FormName();
}
