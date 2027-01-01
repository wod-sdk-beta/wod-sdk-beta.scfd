using System.Text.Json;
using System.Text.RegularExpressions;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>The generic packages name no source and no host: what a site needs, its own package supplies.</summary>
/// <remarks>Reads <c>packages/</c> without comments, migrations and the test kit; a source joins by its folder.</remarks>
public sealed partial class SourceNameTests
{
    private static readonly string Root = SolutionAssemblies.SolutionFolder();

    /// <summary>The names that stay: a file under <c>packages/</c>, the name and why it is no site rule there.</summary>
    private static readonly (string File, string Name, string Reason)[] Exempt =
    [
        ("Module/Tagging/ContactScrub.cs", "Telegram", "the messenger whose handles any author writes into a text"),
        ("Module/Tagging/ContactScrub.cs", "t.me", "that handle's link form"),
        ("Module/Tagging/PhoneScrub.cs", "Telegram", "the messenger label any author writes beside a phone number"),
        ("SourceCollection.Aggregates/Sources/Constants/ContentSourceSettingsConstants.cs", "Telegram",
            "a stored retention class, one of the rows 003-content-sources seeds"),
    ];

    [Fact]
    public void Packages_ShouldNameNoSourceOrHost_InCode()
    {
        var names = KnownNames();
        // A scan that knows no source and no host would pass on anything.
        Assert.Contains(names, name => name.Name == "Olx");
        Assert.Contains(names, name => name.Name == "cdninstagram.com");

        var found = Directory.EnumerateFiles(Path.Combine(Root, "packages"), "*", SearchOption.AllDirectories)
            .Select(path => (Path: path, File: Path.GetRelativePath(Path.Combine(Root, "packages"), path).Replace('\\', '/')))
            .Where(file => IsScanned(file.File))
            .SelectMany(file =>
            {
                var code = Code(File.ReadAllText(file.Path));

                return names.Where(name => name.Pattern.IsMatch(code)).Select(name => (file.File, name.Name));
            })
            .ToList();
        var offenders = found.Where(hit => !Exempt.Any(exempt => exempt.File == hit.File && exempt.Name == hit.Name))
            .Select(hit => $"packages/{hit.File} names {hit.Name}")
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
        // An exemption nothing needs would let the next such name pass unseen.
        Assert.All(Exempt, exempt => Assert.Contains((exempt.File, exempt.Name), found));
    }

    [Fact]
    public void Code_ShouldDropCommentsAndKeepStrings()
    {
        var code = Code(""""
            /// <summary>Olx</summary>
            var url = "https://olx.uz/a"; // Uybor
            /* Joymee */ var pattern = @"t\.me""/x"; var raw = """ // Etagi """;
            """");

        Assert.Contains("https://olx.uz/a", code);
        Assert.Contains("t.me", code);
        Assert.Contains("Etagi", code);
        Assert.DoesNotContain("Uybor", code);
        Assert.DoesNotContain("Joymee", code);
        Assert.DoesNotContain("<summary>Olx", code);
    }

    [Theory]
    [InlineData("InstagramConstants.CdnHostSuffix", true)]
    [InlineData("using X.SocialMedia.Instagram.Constants;", true)]
    [InlineData("birbir.ad.v1", true)]
    [InlineData("BirBirSchema", true)]
    [InlineData("AddScfdOlx()", true)]
    [InlineData("Immovable property", false)]
    public void Pattern_ShouldFindASourceName_AtTheStartOfAWord(string code, bool isNamed)
    {
        Assert.Equal(isNamed, new[] { Word("Instagram"), Word("BirBir"), Word("Olx"), Word("Immo") }.Any(pattern => pattern.IsMatch(code)));
    }

    private static bool IsScanned(string file)
    {
        return (file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".csproj", StringComparison.Ordinal))
            && !file.StartsWith("Testing/", StringComparison.Ordinal)
            && !file.Split('/').Any(part => part is "bin" or "obj" or "Migrations");
    }

    private static List<(string Name, Regex Pattern)> KnownNames()
    {
        // A source's folder holds its reader or its adapter under its own name.
        var sources = Directory.GetDirectories(Path.Combine(Root, "sources"))
            .Where(folder => Directory.EnumerateFiles(folder, $"{Path.GetFileName(folder)}*CaptureReader.cs").Any()
                || File.Exists(Path.Combine(folder, $"{Path.GetFileName(folder)}SourceAdapter.cs")))
            .ToList();
        var hosts = sources.Append(Path.Combine(Root, "sources", "Module"))
            .Append(Path.Combine(Root, "to-extract", "eca", "packages", "SocialMedia", "Instagram"))
            .Append(Path.Combine(Root, "to-extract", "eca", "packages", "SocialMedia", "Telegram"))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            .Where(path => (path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".json", StringComparison.Ordinal))
                && !Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => HostLiteral().Matches(Code(File.ReadAllText(path))).Select(match => match.Groups["host"].Value))
            .Select(host => host.ToLowerInvariant())
            .Where(host => !Vocabularies.Contains(host))
            .Distinct(StringComparer.Ordinal);
        using var catalog = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Root, "sources", "Module", "Ocharo", "ocharo-event-sources.json")));
        var publishers = catalog.RootElement.GetProperty("contentPublishers").EnumerateArray()
            .Select(publisher => publisher.GetProperty("id").GetString()!)
            .ToList();

        return
        [
            .. sources.Select(folder => Path.GetFileName(folder)).Select(name => (name, Word(name))),
            .. hosts.Select(host => (host, new Regex($"(?<![A-Za-z0-9-]){Regex.Escape(host)}(?![A-Za-z0-9-])", RegexOptions.IgnoreCase))),
            // A publisher key is only a name where the code states exactly it.
            .. publishers.Select(key => ($"\"{key}\"", new Regex(Regex.Escape($"\"{key}\"")))),
        ];
    }

    /// <summary>Matches the name where a word or a camel-case part begins and no lower-case letter continues it.</summary>
    private static Regex Word(string name)
    {
        return new($"(?:(?<![A-Za-z])|(?<=[a-z])(?=[A-Z]))(?i:{Regex.Escape(name)})(?![a-z])");
    }

    /// <summary>Returns the source without its comments, with a regular expression's escaped dots read as dots.</summary>
    private static string Code(string source)
    {
        return StringOrComment()
            .Replace(source, match => match.Groups["comment"].Success ? " " : match.Value)
            .Replace(@"\.", ".", StringComparison.Ordinal);
    }

    /// <summary>The hosts of the vocabularies every reader states, which no publisher owns.</summary>
    private static readonly HashSet<string> Vocabularies = new(StringComparer.Ordinal)
    {
        "schema.org", "www.w3.org", "w3.org", "purl.org", "json-schema.org",
    };

    [GeneratedRegex("""(?<comment>//[^\n]*|/\*[\s\S]*?\*/|<!--[\s\S]*?-->)|"{3,}[\s\S]*?"{3,}|(?:@\$?|\$@)"(?:""|[^"])*"|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+'""")]
    internal static partial Regex StringOrComment();

    [GeneratedRegex("""(?:https?://|"\.?)(?:www\.)?(?<host>(?:[a-z0-9-]+\.)+(?:uz|com|net|org|ru|me|io|am|by|kz|tj|kg|ae|ge|tr))(?=["/?#:\\])""",
        RegexOptions.IgnoreCase)]
    private static partial Regex HostLiteral();
}
