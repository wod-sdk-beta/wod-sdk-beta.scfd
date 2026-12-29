using System.Text.RegularExpressions;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Testing.Errors;

namespace Scfd.Tests.Architecture.Errors;

/// <summary>An error that can reach a caller is built from a declared text, and every declared text is whole.</summary>
/// <remarks>Described in <c>packages/Abstractions/Errors/errors.md</c>.</remarks>
public sealed partial class ErrorTextTests
{
    private const string UnmovedFile = "UnmovedErrorTexts.txt";

    private static readonly string Root = SolutionAssemblies.SolutionFolder();

    /// <summary>The folders whose errors can become a problem body.</summary>
    private static readonly string[] ScannedFolders = ["packages/Abstractions", "packages/Validation", "packages/Module", "packages/Hosting", "service", "sources"];

    /// <summary>The files whose errors never become a problem body, by the end of their path, and why.</summary>
    private static readonly (string PathEnd, string Reason)[] Exempt =
    [
        ("/ListingFieldInput.cs", "its conflicts are field codes of a listing, not errors"),
        ("/OlxSourceCollectionBroker.cs", "the collection library runs in a caller's process, without a host"),
        ("/PostgresContentSourceSettingsRepository.cs", "the content sync at start logs it"),
        ("/ContentPublisherErrors.cs", "the content sync at start logs it"),
        ("/ContentPublisherSyncService.cs", "the content sync at start logs it"),
        ("/ContentSourceCategoryErrors.cs", "the content sync at start logs it"),
        ("/ContentSourceSyncErrors.cs", "the content sync at start logs it"),
        ("/ContentUpsertErrors.cs", "the content sync at start logs it"),
        ("/StoreMigrationRunnerService.cs", "the migrate verbs print it, and a start refuses with it"),
    ];

    /// <summary>The folders under the scanned ones that never answer a request, and why.</summary>
    private static readonly (string Folder, string Reason)[] ExemptFolders =
    [
        ("sources/Collection/", "the collection library runs in a caller's process, without a host"),
        ("sources/Collection.Abstractions/", "the collection library runs in a caller's process, without a host"),
        ("sources/Collection.Testing/", "the library's test kit"),
    ];

    private static readonly IReadOnlyList<ErrorText> Declared = [.. SolutionAssemblies.Read().SelectMany(assembly => assembly.DeclaredErrorTexts())];

    [Fact]
    public void DeclaredTexts_ShouldBeWhole_InEveryLanguage()
    {
        // A scan that finds no text would pass on anything.
        Assert.Contains(RunErrorTexts.NotFound, Declared);

        var dotted = Declared.Where(text => text.Key != RunErrors.PageTokenInvalidKey).ToList();
        string[] failures =
        [
            .. ErrorTextChecks.Keys(dotted, ScfdErrorText.KeyPattern),
            .. ErrorTextChecks.Languages(Declared, ScfdLanguageConstants.Translated.ToArray()),
            .. ErrorTextChecks.Arguments(Declared),
            .. ErrorTextChecks.Plurals(Declared),
            .. ErrorTextChecks.Rendering(Declared),
        ];

        Assert.True(failures.Length == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void DeclaredTexts_ShouldSayEachSentenceOnce()
    {
        // A label, such as the name of a state, may repeat; a repeated sentence is one cause under two keys.
        var repeated = Declared.Where(text => text.Text.EndsWith('.')).GroupBy(text => text.Text, StringComparer.Ordinal).Where(group => group.Count() > 1)
            .Select(group => $"{string.Join(", ", group.Select(text => text.Key))} say the same sentence: keep one text (errors.md).")
            .ToList();

        Assert.True(repeated.Count == 0, string.Join(Environment.NewLine, repeated));
    }

    [Fact]
    public void Errors_ShouldBeBuiltFromADeclaredText_UnlessTheirFileIsListed()
    {
        var found = Sources().Select(file => (file.Path, Count: LiteralErrors().Count(file.Code))).Where(file => file.Count > 0)
            .ToDictionary(file => file.Path, file => file.Count, StringComparer.Ordinal);
        var listed = File.ReadAllLines(Path.Combine(Root, "tests/Scfd.Tests.Architecture/Errors", UnmovedFile))
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(' '))
            .ToDictionary(line => line[0], line => int.Parse(line[1], System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);

        // An exemption nothing needs would let the next such file pass unseen.
        var files = Directory.EnumerateFiles(Root, "*.cs", SearchOption.AllDirectories).Select(file => file.Replace('\\', '/')).ToList();
        Assert.All(Exempt, exempt => Assert.Contains(files, file => file.EndsWith(exempt.PathEnd, StringComparison.Ordinal)));

        var failures = found.Keys.Union(listed.Keys).Order(StringComparer.Ordinal)
            .Select(path => (Path: path, Found: found.GetValueOrDefault(path), Listed: listed.GetValueOrDefault(path)))
            .Where(file => file.Found != file.Listed)
            .Select(file => file.Found > file.Listed
                ? $"{file.Path} builds {file.Found} errors from their own string, {file.Listed} are listed: declare the text (errors.md)."
                : $"{file.Path} builds {file.Found} errors from their own string, {file.Listed} are listed: lower {UnmovedFile}, or drop the line at 0.")
            .ToList();

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Theory]
    [InlineData("AppErrorFactory.NotFound(\"Gone.\")", 1)]
    [InlineData("AppErrorFactory.Conflict(\n    $\"Gone {id}.\")", 1)]
    [InlineData("AppErrorFactory.Validation(message)", 1)]
    [InlineData("AppError.Of(AppErrorType.Conflict, message)", 1)]
    [InlineData("RegistrationErrors.Invalid(reason)", 1)]
    [InlineData("return Missing<PostModel>(\"Gone.\");", 1)]
    [InlineData("static Result<T> Invalid<T>(string message) => Result<T>.Fail(AppErrorFactory.Validation(message));", 1)]
    [InlineData("AppErrorFactory.Unauthorized()", 0)]
    [InlineData("RunErrorTexts.NotFound.ToError(AppErrorType.NotFound)", 0)]
    [InlineData("rule.Must(IsKnown).WithMessage(\"Unknown.\")", 1)]
    public void LiteralErrors_ShouldCountAnErrorWithItsOwnString(string code, int expected)
    {
        Assert.Equal(expected, LiteralErrors().Count(code));
    }

    [Fact]
    public void Arguments_ShouldBeThoseOfTheText_WhereverAnErrorOrASentenceIsBuilt()
    {
        var byField = SolutionAssemblies.Read().SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.ContainsGenericParameters)
            .SelectMany(type => type.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            .Where(field => field.FieldType == typeof(ErrorText))
            .ToDictionary(field => $"{field.DeclaringType!.Name}.{field.Name}", field => (ErrorText)field.GetValue(null)!, StringComparer.Ordinal);
        Assert.Equal(Declared.Count, byField.Count);

        List<string> failures = [];
        var built = 0;
        // An exempt file builds sentences too, and an argument missed there would throw while a page is read.
        foreach (var (path, code) in AllSources())
            foreach (Match call in TextCall().Matches(code))
            {
                if (!byField.TryGetValue(call.Groups[1].Value, out var text))
                    continue;

                built++;
                // The arguments of a sentence inside this one are its own.
                var names = ArgumentName().Matches(InnerList().Replace(call.Groups[2].Value, string.Empty)).Select(name => name.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
                if (!names.SetEquals(text.Arguments))
                    failures.Add($"{path} builds {call.Groups[1].Value} with [{string.Join(", ", names)}], not [{string.Join(", ", text.Arguments)}].");
            }

        Assert.True(built > 0, "no error is built from a declared text");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static IEnumerable<(string Path, string Code)> Sources() => AllSources().Where(file =>
        !ExemptFolders.Any(exempt => file.Path.StartsWith(exempt.Folder, StringComparison.Ordinal))
        && !Exempt.Any(exempt => file.Path.EndsWith(exempt.PathEnd, StringComparison.Ordinal)));

    private static IEnumerable<(string Path, string Code)> AllSources() =>
        from folder in ScannedFolders
        from file in Directory.EnumerateFiles(Path.Combine(Root, folder), "*.cs", SearchOption.AllDirectories)
        let path = Path.GetRelativePath(Root, file).Replace('\\', '/')
        where !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal)
        select (path, Comments().Replace(File.ReadAllText(file), string.Empty));

    /// <summary>Matches an error or a rule with its own message, built directly or through a file's short helper.</summary>
    [GeneratedRegex(@"\b(?:AppErrorFactory\.\w+|AppError\.(?:Of|FromException)|WithMessage|(?:Invalid|Missing|Conflict)(?:<[^()]+>)?)\(\s*(?!string )[^\s)]")]
    private static partial Regex LiteralErrors();

    /// <summary>Matches the build of one error or sentence: the text's class and field, then the arguments.</summary>
    [GeneratedRegex(@"\b(\w+Texts\.\w+)\.(?:ToError\(\s*[\w.]+\s*,?|ToText\()(?=\s*(\[(?>[^\[\]]|(?<open>\[)|(?<-open>\]))*(?(open)(?!))\])?\s*\))")]
    private static partial Regex TextCall();

    /// <summary>Matches the bracketed list of a call inside the arguments.</summary>
    [GeneratedRegex(@"(?<!^)\[(?>[^\[\]]|(?<open>\[)|(?<-open>\]))*(?(open)(?!))\]")]
    private static partial Regex InnerList();

    [GeneratedRegex(@"[\[,]\s*\(""(\w+)"",")]
    private static partial Regex ArgumentName();

    [GeneratedRegex(@"^\s*//.*$", RegexOptions.Multiline)]
    private static partial Regex Comments();
}
